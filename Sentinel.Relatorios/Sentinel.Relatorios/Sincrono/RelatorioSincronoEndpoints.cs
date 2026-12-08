using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Polly.CircuitBreaker;
using Polly.Timeout;
using Sentinel.Relatorios.Assincrono;

namespace Sentinel.Relatorios.Sincrono
{
    public static class RelatorioSincronoEndpoints
    {
        public const string PoliticaBulkhead = "bulkhead-sincrono";

        public static IEndpointRouteBuilder MapRelatoriosSincronos(this IEndpointRouteBuilder app)
        {
            var grupo = app.MapGroup("/relatorios/sincrono")
                .WithTags("Síncrono (HTTP)")
                .RequireRateLimiting(PoliticaBulkhead);

            grupo.MapGet("/maquinas/{idMaquina}", GerarRelatorioAsync)
                .WithName("RelatorioSincronoMaquina")
                .WithSummary("Consulta Monitoramento e Análise via HTTP, em paralelo, no momento da requisição.");

            return app;
        }

        private static async Task<IResult> GerarRelatorioAsync(
            string idMaquina, int? limite, MonitoramentoClient monitoramento, AnaliseClient analise,
            RelatoriosDbContext db, CancellationToken ct)
        {
            var cronometro = Stopwatch.StartNew();
            var quantidade = Math.Clamp(limite ?? 20, 1, 200);

            var tarefaLeituras = ChamarAsync(() => monitoramento.ListarLeiturasAsync(idMaquina, quantidade, ct), "Sentinel.Monitoramento.Sensores");
            var tarefaAnalises = ChamarAsync(() => analise.ListarAnalisesAsync(idMaquina, quantidade, ct), "Sentinel.Analise.Preditiva");

            var (leituras, erroLeituras) = await tarefaLeituras;
            var (analises, erroAnalises) = await tarefaAnalises;

            var avisos = new List<string>();
            var fontes = new Dictionary<string, string>
            {
                ["leituras"] = leituras is null ? "indisponivel" : "Sentinel.Monitoramento.Sensores (tempo real)",
                ["analises"] = analises is null ? "indisponivel" : "Sentinel.Analise.Preditiva (tempo real)"
            };

            if (erroLeituras is not null)
            {
                avisos.Add(erroLeituras);

                var locais = await db.Leituras.AsNoTracking()
                    .Where(l => l.IdMaquina == idMaquina)
                    .OrderByDescending(l => l.Horario)
                    .Take(quantidade)
                    .ToListAsync(ct);

                if (locais.Count > 0)
                {
                    leituras = locais
                        .Select(l => new LeituraDto(l.Id, l.IdMaquina, IdSensor: "", l.TipoSensor, l.Valor, l.Horario))
                        .ToList();
                    fontes["leituras"] = "cache local do Relatórios (fallback)";
                    avisos.Add($"Leituras exibidas a partir do cache local, atualizado até {locais.Max(l => l.RecebidoEm):O}. Podem estar desatualizadas.");
                }
            }

            if (erroAnalises is not null)
                avisos.Add(erroAnalises);

            var relatorio = new RelatorioMaquinaSincrono(
                idMaquina,
                Modo: "sincrono",
                GeradoEm: DateTime.UtcNow,
                TempoRespostaMs: cronometro.ElapsedMilliseconds,
                Fontes: fontes,
                Leituras: leituras,
                Analises: analises,
                Avisos: avisos);

            return leituras is null && analises is null
                ? Results.Json(relatorio, statusCode: StatusCodes.Status503ServiceUnavailable)
                : Results.Ok(relatorio);
        }

        private static async Task<(T? Resultado, string? Erro)> ChamarAsync<T>(Func<Task<T>> chamada, string servico)
            where T : class
        {
            try
            {
                return (await chamada(), null);
            }
            catch (BrokenCircuitException)
            {
                return (null, $"{servico}: circuit breaker ABERTO. A chamada nem foi feita, para não insistir num serviço que está falhando.");
            }
            catch (TimeoutRejectedException)
            {
                return (null, $"{servico}: não respondeu dentro do tempo limite.");
            }
            catch (HttpRequestException ex)
            {
                return (null, $"{servico}: indisponível ({ex.Message}).");
            }
        }
    }
}
