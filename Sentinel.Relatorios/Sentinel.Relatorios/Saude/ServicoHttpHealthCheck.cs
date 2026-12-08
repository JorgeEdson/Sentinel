using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Sentinel.Relatorios.Saude
{
    public class ServicoHttpHealthCheck(IHttpClientFactory httpClientFactory, string urlBase) : IHealthCheck
    {
        public const string NomeCliente = "health-dependencias";

        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
        {
            var url = $"{urlBase.TrimEnd('/')}/health/ready";
            try
            {
                using var resposta = await httpClientFactory.CreateClient(NomeCliente).GetAsync(url, cancellationToken);
                return resposta.IsSuccessStatusCode
                    ? HealthCheckResult.Healthy($"{url} respondeu {(int)resposta.StatusCode}.")
                    : new HealthCheckResult(context.Registration.FailureStatus, $"{url} respondeu {(int)resposta.StatusCode}.");
            }
            catch (Exception ex)
            {
                return new HealthCheckResult(context.Registration.FailureStatus, $"{url} inacessível.", ex);
            }
        }
    }
}
