using System.Diagnostics.Metrics;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry;
using Sentinel.Monitoramento.Sensores.Dados;
using Sentinel.Monitoramento.Sensores.Observabilidade;

namespace Sentinel.Monitoramento.Sensores.Services
{
    public sealed class PublicadorOutbox(
        IServiceScopeFactory scopeFactory,
        RabbitMQService rabbitMQService,
        IConfiguration configuration,
        ILogger<PublicadorOutbox> logger) : BackgroundService
    {
        private static long _pendentes;

        private static readonly ObservableGauge<long> Pendentes = Telemetria.Medidor.CreateObservableGauge(
            "sentinel.outbox.pendentes", () => Interlocked.Read(ref _pendentes),
            description: "Mensagens gravadas no outbox e ainda não publicadas no RabbitMQ");

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var intervalo = TimeSpan.FromMilliseconds(configuration.GetValue("Outbox:IntervaloMs", 1000));
            var tamanhoLote = configuration.GetValue("Outbox:TamanhoLote", 50);

            using var timer = new PeriodicTimer(intervalo);
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await PublicarPendentesAsync(tamanhoLote, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    logger.LogWarning("Ciclo do outbox falhou ({Erro}). Nova tentativa no próximo ciclo.", ex.Message);
                }
            }
        }

        private async Task PublicarPendentesAsync(int tamanhoLote, CancellationToken ct)
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SensoresDbContext>();

            List<Modelos.MensagemOutbox> mensagens;
            using (SuppressInstrumentationScope.Begin())
            {
                mensagens = await db.Outbox
                    .Where(m => m.PublicadaEm == null)
                    .OrderBy(m => m.CriadaEm)
                    .Take(tamanhoLote)
                    .ToListAsync(ct);
            }

            foreach (var mensagem in mensagens)
            {
                if (rabbitMQService.Publicar(mensagem, out var erro))
                {
                    mensagem.PublicadaEm = DateTime.UtcNow;
                }
                else
                {
                    mensagem.Tentativas++;
                    mensagem.UltimoErro = erro;
                    break;
                }
            }

            using (SuppressInstrumentationScope.Begin())
            {
                if (mensagens.Count > 0)
                    await db.SaveChangesAsync(ct);

                Interlocked.Exchange(ref _pendentes, await db.Outbox.CountAsync(m => m.PublicadaEm == null, ct));
            }
        }
    }
}
