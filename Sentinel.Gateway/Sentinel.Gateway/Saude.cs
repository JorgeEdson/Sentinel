using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Yarp.ReverseProxy;

namespace Sentinel.Gateway
{
    public static class Saude
    {
        public static IEndpointRouteBuilder MapEndpointsDeSaude(this IEndpointRouteBuilder app)
        {
            app.MapHealthChecks("/health/live").AllowAnonymous();
            app.MapHealthChecks("/health/ready").AllowAnonymous();

            app.MapGet("/health/destinos", (IProxyStateLookup estado) =>
                estado.GetClusters().Select(cluster => new
                {
                    Cluster = cluster.ClusterId,
                    Destinos = cluster.Destinations.Select(destino => new
                    {
                        Nome = destino.Key,
                        Endereco = destino.Value.Model.Config.Address,
                        Saude = destino.Value.Health.Active.ToString()
                    })
                }))
                .AllowAnonymous();

            return app;
        }
    }
}
