using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry;
using OpenTelemetry.Context.Propagation;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Sentinel.Analise.Preditiva.Dados;
using Sentinel.Analise.Preditiva.Dominio;
using Sentinel.Analise.Preditiva.Modelos;
using Sentinel.Analise.Preditiva.Observabilidade;

namespace Sentinel.Analise.Preditiva.Services
{
    public sealed class ConsumidorDadosSensor(
        IConnection connection,
        IConfiguration configuration,
        IServiceScopeFactory scopeFactory,
        ILogger<ConsumidorDadosSensor> logger) : BackgroundService
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter() }
        };

        private static readonly int SensoresPorMaquina = Enum.GetValues<TipoSensor>().Length;

        private static readonly Counter<long> AnalisesRealizadas =
            Telemetria.Medidor.CreateCounter<long>("sentinel.analises.realizadas", description: "Análises preditivas por classificação");
        private static readonly Histogram<double> TempoAgrupamento =
            Telemetria.Medidor.CreateHistogram<double>("sentinel.analises.tempo_agrupamento", unit: "ms",
                description: "Tempo entre a primeira e a última leitura de um grupo chegar");

        private readonly Dictionary<(string IdMaquina, DateTime Horario), Dictionary<TipoSensor, LeituraPendente>> _buffer = new();

        private sealed record LeituraPendente(DadosSensor Leitura, ulong DeliveryTag, PropagationContext Contexto, DateTime RecebidaEm,
            IBasicProperties Propriedades, byte[] Corpo);

        private IModel? _canalConsumo;
        private IModel? _canalPublicacao;
        private Reprocessamento? _reprocessamento;

        protected override Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var fila = configuration["RabbitMQ:Queues:DadosSensor"] ?? "dados-sensor-queue";

            _canalPublicacao = connection.CreateModel();
            _canalPublicacao.ConfirmSelect();

            _canalConsumo = connection.CreateModel();
            _canalConsumo.BasicQos(prefetchSize: 0, prefetchCount: 100, global: false);

            _reprocessamento = new Reprocessamento(_canalConsumo, fila,
                configuration["RabbitMQ:Reprocessamento:Exchange"] ?? "sentinel.reprocessamento",
                configuration.GetValue("RabbitMQ:Reprocessamento:MaximoTentativas", 3),
                logger);

            var consumer = new AsyncEventingBasicConsumer(_canalConsumo);
            consumer.Received += ProcessarMensagemAsync;

            _canalConsumo.BasicConsume(fila, autoAck: false, consumer);
            logger.LogInformation("Consumindo a fila {Fila}", fila);

            return Task.CompletedTask;
        }

        private async Task ProcessarMensagemAsync(object sender, BasicDeliverEventArgs ea)
        {
            var canal = _canalConsumo!;

            DadosSensor? leitura;
            try
            {
                leitura = JsonSerializer.Deserialize<DadosSensor>(ea.Body.Span, JsonOptions);
            }
            catch (JsonException ex)
            {
                _reprocessamento!.Falhou(ea.DeliveryTag, ea.BasicProperties, ea.Body, ex, transitorio: false);
                return;
            }

            if (leitura is null || string.IsNullOrWhiteSpace(leitura.IdMaquina))
            {
                _reprocessamento!.Falhou(ea.DeliveryTag, ea.BasicProperties, ea.Body,
                    new InvalidDataException("Leitura sem IdMaquina."), transitorio: false);
                return;
            }

            var chave = (leitura.IdMaquina, leitura.Horario);
            if (!_buffer.TryGetValue(chave, out var grupo))
                _buffer[chave] = grupo = new();

            if (grupo.TryGetValue(leitura.TipoSensor, out var anterior))
                canal.BasicAck(anterior.DeliveryTag, multiple: false);

            grupo[leitura.TipoSensor] = new LeituraPendente(leitura, ea.DeliveryTag,
                PropagacaoMensageria.Extrair(ea.BasicProperties), DateTime.UtcNow,
                ea.BasicProperties, ea.Body.ToArray());

            if (grupo.Count < SensoresPorMaquina)
                return;

            _buffer.Remove(chave);

            var pendentes = grupo.Values.ToList();
            var ultima = pendentes.MaxBy(p => p.RecebidaEm)!;
            var links = pendentes.Where(p => p != ultima).Select(p => new ActivityLink(p.Contexto.ActivityContext));

            Baggage.Current = ultima.Contexto.Baggage;
            using var activity = Telemetria.Fonte.StartActivity(
                $"{configuration["RabbitMQ:Queues:DadosSensor"] ?? "dados-sensor-queue"} process",
                ActivityKind.Consumer, ultima.Contexto.ActivityContext, links: links);
            activity?.SetTag("messaging.system", "rabbitmq");
            activity?.SetTag("messaging.batch.message_count", pendentes.Count);
            activity?.SetTag("sentinel.maquina", leitura.IdMaquina);

            TempoAgrupamento.Record((ultima.RecebidaEm - pendentes.Min(p => p.RecebidaEm)).TotalMilliseconds);

            try
            {
                await ProcessarGrupoAsync(pendentes.Select(p => p.Leitura).ToList(), activity);

                foreach (var pendente in pendentes)
                    canal.BasicAck(pendente.DeliveryTag, multiple: false);
            }
            catch (Exception ex)
            {
                activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
                activity?.AddException(ex);

                foreach (var pendente in pendentes)
                    _reprocessamento!.Falhou(pendente.DeliveryTag, pendente.Propriedades, pendente.Corpo, ex, transitorio: true);
            }
        }

        private async Task ProcessarGrupoAsync(IReadOnlyCollection<DadosSensor> leituras, Activity? activity)
        {
            var analise = ClassificadorRisco.Analisar(leituras);

            using (var scope = scopeFactory.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AnaliseDbContext>();

                var existente = await db.Analises.AsNoTracking()
                    .FirstOrDefaultAsync(a => a.IdMaquina == analise.IdMaquina && a.Horario == analise.Horario);

                if (existente is not null)
                {
                    activity?.SetTag("sentinel.reprocessamento", true);
                    logger.LogInformation("Análise da máquina {IdMaquina} em {Horario} já existia (reentrega): nada duplicado.",
                        analise.IdMaquina, analise.Horario);
                    analise = existente;
                }
                else
                {
                    db.Analises.Add(analise);
                    await db.SaveChangesAsync();
                    AnalisesRealizadas.Add(1, new KeyValuePair<string, object?>("classificacao", analise.Classificacao.ToString()));
                }
            }

            activity?.SetTag("sentinel.classificacao", analise.Classificacao.ToString());
            logger.LogInformation("Análise {IdAnalise} da máquina {IdMaquina}: {Classificacao}",
                analise.Id, analise.IdMaquina, analise.Classificacao);

            if (analise.Classificacao != Classificacao.Normal)
                PublicarAlerta(analise);
        }

        private void PublicarAlerta(AnalisePreditiva analise)
        {
            var tipo = analise.Classificacao == Classificacao.Critico ? "Critico" : "Alerta";
            var exchange = configuration[$"RabbitMQ:Exchanges:{tipo}"] ?? $"{tipo.ToLower()}-exchange";
            var routingKey = configuration[$"RabbitMQ:RoutingKeys:{tipo}"] ?? $"{tipo.ToLower()}-key";

            var alerta = new Alerta
            {
                Id = analise.Id,
                IdAnalise = analise.Id,
                IdMaquina = analise.IdMaquina,
                Classificacao = analise.Classificacao,
                Mensagem = ClassificadorRisco.MensagemAlerta(analise),
                Horario = analise.Horario
            };

            using var activity = Telemetria.Fonte.StartActivity($"{exchange} publish", ActivityKind.Producer);
            PropagacaoMensageria.MarcarMensageria(activity, exchange, routingKey, alerta.Id.ToString());

            var canal = _canalPublicacao!;
            var props = canal.CreateBasicProperties();
            props.Persistent = true;
            props.ContentType = "application/json";
            props.MessageId = alerta.Id.ToString();
            props.Type = tipo == "Critico" ? "AlertaCriticoGerado" : "AlertaGerado";
            PropagacaoMensageria.Injetar(activity, props);

            canal.BasicPublish(exchange, routingKey, mandatory: false, props, JsonSerializer.SerializeToUtf8Bytes(alerta, JsonOptions));
            canal.WaitForConfirmsOrDie(TimeSpan.FromSeconds(5));

            logger.LogInformation("Alerta {IdAlerta} publicado em {Exchange}", alerta.Id, exchange);
        }

        public override void Dispose()
        {
            _canalConsumo?.Dispose();
            _canalPublicacao?.Dispose();
            base.Dispose();
        }
    }
}
