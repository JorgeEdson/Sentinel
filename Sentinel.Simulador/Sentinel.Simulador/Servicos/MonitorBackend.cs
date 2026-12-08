using OpenTelemetry;
using Sentinel.Simulador.Modelos;

namespace Sentinel.Simulador.Servicos
{
    public class MonitorBackend(GatewayClient gateway, EstadoSimulacao estado, IConfiguration configuration) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var intervalo = TimeSpan.FromSeconds(configuration.GetValue("Monitor:IntervaloSegundos", 5));
            using var timer = new PeriodicTimer(intervalo);

            do
            {
                using (SuppressInstrumentationScope.Begin())
                    estado.Backend = await ConsultarAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }

        private async Task<EstadoBackend> ConsultarAsync(CancellationToken ct)
        {
            var erros = new List<string>();

            var destinos = await Tentar(() => gateway.ObterSaudeDestinosAsync(ct), "saúde", erros);
            var resumo = await Tentar(() => gateway.ObterResumoAsync(ct), "relatório assíncrono", erros);
            var analises = await Tentar(() => gateway.ObterAnalisesAsync(100, ct), "análises", erros);

            return new EstadoBackend
            {
                Destinos = destinos ?? estado.Backend.Destinos,
                Resumo = resumo ?? estado.Backend.Resumo,
                Analises = analises ?? estado.Backend.Analises,
                AtualizadoEm = DateTime.UtcNow,
                Erro = erros.Count == 0 ? null : string.Join(" | ", erros)
            };
        }

        private static async Task<T?> Tentar<T>(Func<Task<T?>> chamada, string nome, List<string> erros) where T : class
        {
            try
            {
                return await chamada();
            }
            catch (Exception ex)
            {
                erros.Add($"{nome}: {ex.Message}");
                return null;
            }
        }
    }
}
