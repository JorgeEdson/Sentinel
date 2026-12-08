using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace Sentinel.Gateway
{
    public static class LimitesDeRequisicao
    {
        public const string PoliticaConsulta = "consulta";
        public const string PoliticaIngestao = "ingestao";

        public static IServiceCollection AddLimitesDeRequisicao(this IServiceCollection services, IConfiguration configuration)
        {
            var consulta = configuration.GetSection("LimitesDeRequisicao:Consulta");
            var ingestao = configuration.GetSection("LimitesDeRequisicao:Ingestao");

            services.AddRateLimiter(o =>
            {
                o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

                o.AddPolicy(PoliticaConsulta, http => RateLimitPartition.GetFixedWindowLimiter(
                    ChaveDoCliente(http),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = consulta.GetValue("Limite", 10),
                        Window = TimeSpan.FromSeconds(consulta.GetValue("JanelaSegundos", 10)),
                        QueueLimit = 0
                    }));

                o.AddPolicy(PoliticaIngestao, http => RateLimitPartition.GetFixedWindowLimiter(
                    ChaveDoCliente(http),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = ingestao.GetValue("Limite", 60),
                        Window = TimeSpan.FromSeconds(ingestao.GetValue("JanelaSegundos", 10)),
                        QueueLimit = 0
                    }));

                o.OnRejected = async (contexto, ct) =>
                {
                    if (contexto.Lease.TryGetMetadata(MetadataName.RetryAfter, out var aguardar))
                        contexto.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(aguardar.TotalSeconds)).ToString();

                    await contexto.HttpContext.Response.WriteAsJsonAsync(new
                    {
                        Erro = "Limite de requisições excedido. Tente novamente em instantes.",
                        Cliente = ChaveDoCliente(contexto.HttpContext)
                    }, ct);
                };
            });

            return services;
        }

        private static string ChaveDoCliente(HttpContext http) =>
            http.User.Identity?.Name
            ?? http.Connection.RemoteIpAddress?.ToString()
            ?? "anonimo";
    }
}
