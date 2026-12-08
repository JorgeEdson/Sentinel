using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Sentinel.Monitoramento.Sensores.Saude
{
    public static class SaudeEndpoints
    {
        public const string TagReady = "ready";

        public static IEndpointRouteBuilder MapEndpointsDeSaude(this IEndpointRouteBuilder app)
        {
            app.MapHealthChecks("/health/live", new HealthCheckOptions
            {
                Predicate = _ => false,
                ResponseWriter = EscreverJsonAsync
            });

            app.MapHealthChecks("/health/ready", new HealthCheckOptions
            {
                Predicate = check => check.Tags.Contains(TagReady),
                ResponseWriter = EscreverJsonAsync
            });

            return app;
        }

        public static Task EscreverJsonAsync(HttpContext http, HealthReport relatorio) =>
            http.Response.WriteAsJsonAsync(new
            {
                Status = relatorio.Status.ToString(),
                DuracaoMs = Math.Round(relatorio.TotalDuration.TotalMilliseconds, 1),
                Verificacoes = relatorio.Entries.Select(e => new
                {
                    Nome = e.Key,
                    Status = e.Value.Status.ToString(),
                    Descricao = e.Value.Description,
                    DuracaoMs = Math.Round(e.Value.Duration.TotalMilliseconds, 1),
                    Erro = e.Value.Exception?.Message
                })
            });
    }
}
