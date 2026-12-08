namespace Sentinel.Simulador.Servicos
{
    public class SimulacaoWorker(EstadoSimulacao estado, ServicoSimulacao simulador, ILogger<SimulacaoWorker> logger) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                if (estado.Rodando)
                {
                    try
                    {
                        await Task.WhenAll(estado.Maquinas().Select(m => simulador.EnviarGrupoAsync(m.Id, m.Cenario, stoppingToken)));
                    }
                    catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                    {
                        logger.LogWarning(ex, "Falha no ciclo de simulação.");
                        estado.Registrar("erro", $"Falha no ciclo: {ex.Message}");
                    }
                }

                await Task.Delay(estado.Rodando ? estado.IntervaloMs : 500, stoppingToken);
            }
        }
    }
}
