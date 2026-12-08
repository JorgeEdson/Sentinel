using System.Diagnostics;
using System.Text;
using RabbitMQ.Client;
using Sentinel.Monitoramento.Sensores.Modelos;
using Sentinel.Monitoramento.Sensores.Observabilidade;

namespace Sentinel.Monitoramento.Sensores.Services
{
    public sealed class RabbitMQService(IConnection connection, ILogger<RabbitMQService> logger) : IDisposable
    {
        private readonly object _lock = new();
        private IModel? _channel;

        public bool Publicar(MensagemOutbox mensagem, out string? erro)
        {
            ActivityContext.TryParse(mensagem.TraceParent, null, out var contextoOriginal);
            using var activity = Telemetria.Fonte.StartActivity($"{mensagem.Exchange} publish", ActivityKind.Producer, contextoOriginal);
            PropagacaoMensageria.MarcarMensageria(activity, mensagem.Exchange, mensagem.RoutingKey, mensagem.Id.ToString());
            activity?.SetTag("sentinel.outbox.espera_ms", (DateTime.UtcNow - mensagem.CriadaEm).TotalMilliseconds);

            lock (_lock)
            {
                try
                {
                    var channel = ObterCanal();

                    var props = channel.CreateBasicProperties();
                    props.Persistent = true;
                    props.ContentType = "application/json";
                    props.MessageId = mensagem.Id.ToString();
                    props.Type = mensagem.Tipo;
                    props.Timestamp = new AmqpTimestamp(new DateTimeOffset(mensagem.CriadaEm).ToUnixTimeSeconds());

                    PropagacaoMensageria.Injetar(activity, props);

                    channel.BasicPublish(mensagem.Exchange, mensagem.RoutingKey, mandatory: true, props, Encoding.UTF8.GetBytes(mensagem.Conteudo));
                    channel.WaitForConfirmsOrDie(TimeSpan.FromSeconds(5));

                    erro = null;
                    return true;
                }
                catch (Exception ex)
                {
                    activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
                    activity?.AddException(ex);
                    logger.LogWarning("Não foi possível publicar a mensagem {Id} do outbox: {Erro}", mensagem.Id, ex.Message);
                    erro = ex.Message;
                    return false;
                }
            }
        }

        private IModel ObterCanal()
        {
            if (_channel is { IsOpen: true })
                return _channel;

            _channel?.Dispose();
            _channel = connection.CreateModel();
            _channel.ConfirmSelect();

            _channel.BasicReturn += (_, ea) =>
                logger.LogWarning("Mensagem sem rota na exchange {Exchange} (routing key {RoutingKey}): {Motivo}",
                    ea.Exchange, ea.RoutingKey, ea.ReplyText);

            return _channel;
        }

        public void Dispose() => _channel?.Dispose();
    }
}
