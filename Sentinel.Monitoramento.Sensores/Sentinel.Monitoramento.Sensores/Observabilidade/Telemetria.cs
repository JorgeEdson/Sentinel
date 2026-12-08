using System.Diagnostics;
using System.Diagnostics.Metrics;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Sentinel.Monitoramento.Sensores.Observabilidade
{
    public static class Telemetria
    {
        public const string NomeServico = "sentinel-monitoramento-sensores";

        public static readonly ActivitySource Fonte = new(NomeServico);
        public static readonly Meter Medidor = new(NomeServico);

        public static WebApplicationBuilder AddObservabilidade(this WebApplicationBuilder builder)
        {
            builder.Services.AddOpenTelemetry()
                .ConfigureResource(r => r.AddService(NomeServico))

                .WithTracing(t => t
                    .AddSource(NomeServico)
                    .AddSource("Npgsql")
                    .AddAspNetCoreInstrumentation(o =>
                    {
                        o.Filter = IgnorarHealthChecks;
                        o.EnrichWithHttpRequest = (activity, request) =>
                        {
                            if (request.Headers.TryGetValue("X-Correlation-Id", out var correlationId))
                                activity.SetTag("sentinel.correlation_id", correlationId.ToString());
                        };
                    })
                    .AddHttpClientInstrumentation(o => o.FilterHttpRequestMessage =
                        req => req.RequestUri?.AbsolutePath.StartsWith("/health") != true))

                .WithMetrics(m => m
                    .AddMeter(NomeServico)
                    .AddMeter("Npgsql")
                    .AddMeter("System.Runtime")
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation())

                .WithLogging(configureBuilder: null, configureOptions: o =>
                {
                    o.IncludeScopes = true;
                    o.IncludeFormattedMessage = true;
                })

                .UseOtlpExporter();

            return builder;
        }

        private static bool IgnorarHealthChecks(HttpContext http) =>
            !http.Request.Path.StartsWithSegments("/health");
    }
}
