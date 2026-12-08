using Microsoft.Extensions.Diagnostics.HealthChecks;
using RabbitMQ.Client;

namespace Sentinel.Monitoramento.Sensores.Saude
{
    public class RabbitMQHealthCheck(IConnection connection) : IHealthCheck
    {
        public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
            Task.FromResult(connection.IsOpen
                ? HealthCheckResult.Healthy($"Conectado a {connection.Endpoint.HostName}:{connection.Endpoint.Port}.")
                : new HealthCheckResult(context.Registration.FailureStatus,
                    "Conexão com o RabbitMQ fechada (reconexão automática em andamento)."));
    }
}
