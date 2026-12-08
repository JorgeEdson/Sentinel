using System.Diagnostics;
using System.Text;
using OpenTelemetry;
using OpenTelemetry.Context.Propagation;
using RabbitMQ.Client;

namespace Sentinel.Monitoramento.Sensores.Observabilidade
{
    public static class PropagacaoMensageria
    {
        private static TextMapPropagator Propagador => Propagators.DefaultTextMapPropagator;

        public static void Injetar(Activity? activity, IBasicProperties props)
        {
            if (activity is null)
                return;

            props.Headers ??= new Dictionary<string, object>();
            Propagador.Inject(new PropagationContext(activity.Context, Baggage.Current), props.Headers,
                (headers, chave, valor) => headers[chave] = Encoding.UTF8.GetBytes(valor));
        }

        public static PropagationContext Extrair(IBasicProperties? props) =>
            Propagador.Extract(default, props?.Headers, (headers, chave) =>
                headers is not null && headers.TryGetValue(chave, out var valor) && valor is byte[] bytes
                    ? new[] { Encoding.UTF8.GetString(bytes) }
                    : Array.Empty<string>());

        public static void MarcarMensageria(Activity? activity, string destino, string? routingKey, string? idMensagem)
        {
            activity?.SetTag("messaging.system", "rabbitmq");
            activity?.SetTag("messaging.destination.name", destino);
            activity?.SetTag("messaging.rabbitmq.destination.routing_key", routingKey);
            activity?.SetTag("messaging.message.id", idMensagem);
        }
    }
}
