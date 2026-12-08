using System.Diagnostics;
using Microsoft.Extensions.Configuration;
using OpenTelemetry;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Sentinel.Alertas.Acoes.Observabilidade
{
    public static class Telemetria
    {
        public const string NomeServico = "sentinel-alertas-acoes";

        public static readonly ActivitySource Fonte = new(NomeServico);

        public static TracerProvider Iniciar(IConfiguration configuration) =>
            Sdk.CreateTracerProviderBuilder()
                .ConfigureResource(r => r.AddService(NomeServico))
                .AddSource(NomeServico)
                .AddSource("Npgsql")
                .AddOtlpExporter(o => o.Endpoint = new Uri(configuration["Otlp:Endpoint"] ?? "http://localhost:4317"))
                .Build();
    }
}
