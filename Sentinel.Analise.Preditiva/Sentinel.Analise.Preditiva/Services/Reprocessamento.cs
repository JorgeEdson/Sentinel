using System.Diagnostics.Metrics;
using System.Text;
using RabbitMQ.Client;
using Sentinel.Analise.Preditiva.Observabilidade;

namespace Sentinel.Analise.Preditiva.Services
{
    public sealed class Reprocessamento(IModel canal, string filaPrincipal, string exchange, int maximoTentativas, ILogger logger)
    {
        private static readonly Counter<long> MensagensComFalha =
            Telemetria.Medidor.CreateCounter<long>("sentinel.mensagens.falhas", description: "Mensagens que falharam, por destino (retry ou dlq)");

        private string Prefixo => filaPrincipal.EndsWith("-queue") ? filaPrincipal[..^"-queue".Length] : filaPrincipal;

        public void Falhou(ulong deliveryTag, IBasicProperties? props, ReadOnlyMemory<byte> corpo, Exception erro, bool transitorio)
        {
            var tentativas = TentativasAnteriores(props);

            if (transitorio && tentativas < maximoTentativas)
            {
                logger.LogWarning(erro, "Falha transitória na fila {Fila} (tentativa {Tentativa} de {Maximo}). Nova tentativa em alguns segundos.",
                    filaPrincipal, tentativas + 1, maximoTentativas + 1);
                MensagensComFalha.Add(1, new KeyValuePair<string, object?>("fila", filaPrincipal), new KeyValuePair<string, object?>("destino", "retry"));
                AgendarNovaTentativa(deliveryTag);
                return;
            }

            var novas = canal.CreateBasicProperties();
            novas.Persistent = true;
            novas.ContentType = props?.ContentType;
            novas.MessageId = props?.MessageId;
            novas.Type = props?.Type;
            novas.Headers = props?.Headers is null ? new Dictionary<string, object>() : new Dictionary<string, object>(props.Headers);
            novas.Headers["x-sentinel-erro"] = Encoding.UTF8.GetBytes(erro.Message);
            novas.Headers["x-sentinel-tipo-erro"] = Encoding.UTF8.GetBytes(erro.GetType().Name);
            novas.Headers["x-sentinel-fila-origem"] = Encoding.UTF8.GetBytes(filaPrincipal);
            novas.Headers["x-sentinel-tentativas"] = tentativas + 1;
            novas.Headers["x-sentinel-falhou-em"] = Encoding.UTF8.GetBytes(DateTime.UtcNow.ToString("O"));

            canal.BasicPublish(exchange, $"{Prefixo}.dlq", mandatory: false, novas, corpo);
            canal.BasicAck(deliveryTag, multiple: false);

            MensagensComFalha.Add(1, new KeyValuePair<string, object?>("fila", filaPrincipal), new KeyValuePair<string, object?>("destino", "dlq"));
            logger.LogError(erro, "Mensagem enviada para a DLQ {Dlq} após {Tentativas} tentativa(s) ({Motivo}).",
                $"{Prefixo}-dlq", tentativas + 1, transitorio ? "tentativas esgotadas" : "erro permanente");
        }

        private void AgendarNovaTentativa(ulong deliveryTag) =>
            canal.BasicReject(deliveryTag, requeue: false);

        private long TentativasAnteriores(IBasicProperties? props)
        {
            if (props?.Headers is null || !props.Headers.TryGetValue("x-death", out var valor) || valor is not IList<object> mortes)
                return 0;

            foreach (var item in mortes)
            {
                if (item is IDictionary<string, object> morte
                    && Texto(morte, "queue") == filaPrincipal
                    && Texto(morte, "reason") == "rejected"
                    && morte.TryGetValue("count", out var contagem))
                    return Convert.ToInt64(contagem);
            }
            return 0;
        }

        private static string? Texto(IDictionary<string, object> dados, string chave) =>
            dados.TryGetValue(chave, out var valor)
                ? valor switch { byte[] bytes => Encoding.UTF8.GetString(bytes), _ => valor?.ToString() }
                : null;
    }
}
