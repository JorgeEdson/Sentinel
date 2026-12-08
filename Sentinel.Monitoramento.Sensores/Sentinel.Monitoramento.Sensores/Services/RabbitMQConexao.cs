using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace Sentinel.Monitoramento.Sensores.Services
{
    public static class RabbitMQConexao
    {
        private const int MaximoTentativas = 10;

        public static IConnection Criar(IConfiguration configuration, ILogger logger, string nomeCliente, bool consumidorAssincrono = false)
        {
            var factory = new ConnectionFactory
            {
                HostName = configuration["RabbitMQ:Host"] ?? "localhost",
                Port = int.TryParse(configuration["RabbitMQ:Port"], out var porta) ? porta : 5672,
                UserName = configuration["RabbitMQ:User"] ?? "admin",
                Password = configuration["RabbitMQ:Password"] ?? "admin",
                ClientProvidedName = nomeCliente,
                AutomaticRecoveryEnabled = true,
                DispatchConsumersAsync = consumidorAssincrono
            };

            for (var tentativa = 1; ; tentativa++)
            {
                try
                {
                    return factory.CreateConnection();
                }
                catch (BrokerUnreachableException ex) when (tentativa < MaximoTentativas)
                {
                    logger.LogWarning("RabbitMQ indisponível (tentativa {Tentativa}/{Maximo}): {Erro}. Nova tentativa em 3s...",
                        tentativa, MaximoTentativas, ex.Message);
                    Thread.Sleep(TimeSpan.FromSeconds(3));
                }
            }
        }
    }
}
