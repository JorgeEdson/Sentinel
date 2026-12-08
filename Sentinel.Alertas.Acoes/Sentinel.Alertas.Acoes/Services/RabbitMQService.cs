using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Sentinel.Alertas.Acoes.Modelos;
using Sentinel.Alertas.Acoes.Observabilidade;

namespace Sentinel.Alertas.Acoes.Services
{
    public sealed class RabbitMQService : IDisposable
    {
        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

        private readonly IConfiguration _configuration;
        private readonly IConnection _connection;
        private readonly IModel _channel;
        private bool _consumindo;

        public event Action<Alerta>? AlertaRecebido;
        public event Action<Alerta>? CriticoRecebido;

        public RabbitMQService(IConfiguration configuration)
        {
            _configuration = configuration;

            var factory = new ConnectionFactory
            {
                HostName = configuration["RabbitMQ:Host"] ?? "localhost",
                Port = int.TryParse(configuration["RabbitMQ:Port"], out var porta) ? porta : 5672,
                UserName = configuration["RabbitMQ:User"] ?? "admin",
                Password = configuration["RabbitMQ:Password"] ?? "admin",
                ClientProvidedName = "sentinel-alertas-acoes",
                AutomaticRecoveryEnabled = true
            };

            _connection = factory.CreateConnection();
            _channel = _connection.CreateModel();
        }

        public void IniciarConsumo()
        {
            if (_consumindo)
                return;
            _consumindo = true;

            Consumir(_configuration["RabbitMQ:Queues:Alerta"] ?? "alerta-queue", alerta => AlertaRecebido?.Invoke(alerta));
            Consumir(_configuration["RabbitMQ:Queues:Critico"] ?? "critico-queue", alerta => CriticoRecebido?.Invoke(alerta));
        }

        private void Consumir(string fila, Action<Alerta> notificar)
        {
            var consumer = new EventingBasicConsumer(_channel);
            consumer.Received += (_, ea) =>
            {
                var contexto = PropagacaoMensageria.Extrair(ea.BasicProperties);
                using var activity = Telemetria.Fonte.StartActivity($"{fila} process", ActivityKind.Consumer, contexto.ActivityContext);
                PropagacaoMensageria.MarcarMensageria(activity, fila, ea.RoutingKey, ea.BasicProperties?.MessageId);

                try
                {
                    var alerta = JsonSerializer.Deserialize<Alerta>(ea.Body.Span, JsonOptions);
                    if (alerta is not null)
                        notificar(alerta);

                    _channel.BasicAck(ea.DeliveryTag, multiple: false);
                }
                catch (Exception ex)
                {
                    activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
                    _channel.BasicReject(ea.DeliveryTag, requeue: false);
                }
            };

            _channel.BasicConsume(fila, autoAck: false, consumer);
        }

        public void Dispose()
        {
            _channel.Dispose();
            _connection.Dispose();
        }
    }
}
