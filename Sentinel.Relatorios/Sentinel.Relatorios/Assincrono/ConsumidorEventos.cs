using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Sentinel.Relatorios.Infra;
using Sentinel.Relatorios.Observabilidade;

namespace Sentinel.Relatorios.Assincrono
{
    public sealed class ConsumidorEventos(
        IConnection connection,
        IConfiguration configuration,
        IServiceScopeFactory scopeFactory,
        ILogger<ConsumidorEventos> logger) : BackgroundService
    {
        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

        private IModel? _canal;

        protected override Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _canal = connection.CreateModel();
            _canal.BasicQos(prefetchSize: 0, prefetchCount: 50, global: false);

            Consumir<EventoDadosSensor>(configuration["RabbitMQ:Queues:Leituras"] ?? "relatorios-leituras-queue", GravarLeituraAsync);
            Consumir<EventoAlerta>(configuration["RabbitMQ:Queues:Alertas"] ?? "relatorios-alertas-queue", GravarAlertaAsync);

            return Task.CompletedTask;
        }

        private void Consumir<TEvento>(string fila, Func<RelatoriosDbContext, TEvento, Task<bool>> gravar)
            where TEvento : class
        {
            var canal = _canal!;
            var reprocessamento = new Reprocessamento(canal, fila,
                configuration["RabbitMQ:Reprocessamento:Exchange"] ?? "sentinel.reprocessamento",
                configuration.GetValue("RabbitMQ:Reprocessamento:MaximoTentativas", 3),
                logger);
            var consumer = new AsyncEventingBasicConsumer(canal);

            consumer.Received += async (_, ea) =>
            {
                var contexto = PropagacaoMensageria.Extrair(ea.BasicProperties);
                Baggage.Current = contexto.Baggage;
                using var activity = Telemetria.Fonte.StartActivity($"{fila} process", ActivityKind.Consumer, contexto.ActivityContext);
                PropagacaoMensageria.MarcarMensageria(activity, fila, ea.RoutingKey, ea.BasicProperties?.MessageId);

                TEvento? evento;
                try
                {
                    evento = JsonSerializer.Deserialize<TEvento>(ea.Body.Span, JsonOptions);
                }
                catch (JsonException ex)
                {
                    reprocessamento.Falhou(ea.DeliveryTag, ea.BasicProperties, ea.Body, ex, transitorio: false);
                    return;
                }

                if (evento is null)
                {
                    reprocessamento.Falhou(ea.DeliveryTag, ea.BasicProperties, ea.Body,
                        new InvalidDataException("Evento vazio."), transitorio: false);
                    return;
                }

                try
                {
                    using var scope = scopeFactory.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<RelatoriosDbContext>();

                    var gravado = await gravar(db, evento);
                    activity?.SetTag("sentinel.evento_repetido", !gravado);
                    if (!gravado)
                        logger.LogInformation("Evento repetido ignorado na fila {Fila} (idempotência).", fila);

                    canal.BasicAck(ea.DeliveryTag, multiple: false);
                }
                catch (Exception ex)
                {
                    activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
                    activity?.AddException(ex);
                    reprocessamento.Falhou(ea.DeliveryTag, ea.BasicProperties, ea.Body, ex, transitorio: true);
                }
            };

            canal.BasicConsume(fila, autoAck: false, consumer);
            logger.LogInformation("Consumindo a fila {Fila}", fila);
        }

        private static async Task<bool> GravarLeituraAsync(RelatoriosDbContext db, EventoDadosSensor evento)
        {
            if (await db.Leituras.AnyAsync(l => l.Id == evento.Id))
                return false;

            db.Leituras.Add(new LeituraRecebida
            {
                Id = evento.Id,
                IdMaquina = evento.IdMaquina,
                TipoSensor = evento.TipoSensor,
                Valor = evento.Valor,
                Horario = ParaUtc(evento.Horario),
                RecebidoEm = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
            return true;
        }

        private static async Task<bool> GravarAlertaAsync(RelatoriosDbContext db, EventoAlerta evento)
        {
            if (await db.Alertas.AnyAsync(a => a.Id == evento.Id))
                return false;

            db.Alertas.Add(new AlertaRecebido
            {
                Id = evento.Id,
                IdMaquina = evento.IdMaquina,
                Classificacao = evento.Classificacao,
                Mensagem = evento.Mensagem,
                Horario = ParaUtc(evento.Horario),
                RecebidoEm = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
            return true;
        }

        private static DateTime ParaUtc(DateTime valor) =>
            valor.Kind == DateTimeKind.Utc ? valor : DateTime.SpecifyKind(valor, DateTimeKind.Utc);

        public override void Dispose()
        {
            _canal?.Dispose();
            base.Dispose();
        }
    }
}
