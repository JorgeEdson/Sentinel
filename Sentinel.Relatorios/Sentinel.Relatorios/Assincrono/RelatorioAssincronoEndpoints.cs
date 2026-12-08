using System.Diagnostics;
using Microsoft.EntityFrameworkCore;

namespace Sentinel.Relatorios.Assincrono
{
    public static class RelatorioAssincronoEndpoints
    {
        private const string Observacao =
            "Dados do banco do próprio Relatórios, atualizados por eventos do RabbitMQ. " +
            "Podem estar alguns instantes atrasados (consistência eventual), mas a consulta não depende de outros serviços. " +
            "Análises 'Normal' não aparecem: a Análise só publica eventos de alerta, e o modelo de leitura só conhece o que é publicado.";

        public static IEndpointRouteBuilder MapRelatoriosAssincronos(this IEndpointRouteBuilder app)
        {
            var grupo = app.MapGroup("/relatorios/assincrono").WithTags("Assíncrono (eventos)");

            grupo.MapGet("/maquinas", ListarMaquinasAsync)
                .WithName("ResumoAssincronoMaquinas")
                .WithSummary("Resumo por máquina, a partir dos eventos já recebidos.");

            grupo.MapGet("/maquinas/{idMaquina}", GerarRelatorioAsync)
                .WithName("RelatorioAssincronoMaquina")
                .WithSummary("Relatório de uma máquina lido do banco próprio do Relatórios.");

            return app;
        }

        private static async Task<IResult> ListarMaquinasAsync(RelatoriosDbContext db, CancellationToken ct)
        {
            var leituras = await db.Leituras
                .GroupBy(l => l.IdMaquina)
                .Select(g => new { IdMaquina = g.Key, Total = g.Count(), Ultima = g.Max(l => l.Horario) })
                .ToListAsync(ct);

            var alertas = await db.Alertas
                .GroupBy(a => a.IdMaquina)
                .Select(g => new
                {
                    IdMaquina = g.Key,
                    Alertas = g.Count(a => a.Classificacao == "Alerta"),
                    Criticos = g.Count(a => a.Classificacao == "Critico")
                })
                .ToListAsync(ct);

            var resumo = leituras.Select(l => l.IdMaquina)
                .Union(alertas.Select(a => a.IdMaquina))
                .OrderBy(id => id)
                .Select(id =>
                {
                    var l = leituras.FirstOrDefault(x => x.IdMaquina == id);
                    var a = alertas.FirstOrDefault(x => x.IdMaquina == id);
                    return new ResumoMaquina(id, l?.Total ?? 0, l?.Ultima, a?.Alertas ?? 0, a?.Criticos ?? 0);
                })
                .ToList();

            return Results.Ok(resumo);
        }

        private static async Task<IResult> GerarRelatorioAsync(string idMaquina, int? limite, RelatoriosDbContext db, CancellationToken ct)
        {
            var cronometro = Stopwatch.StartNew();
            var quantidade = Math.Clamp(limite ?? 20, 1, 200);

            var leituras = await db.Leituras.AsNoTracking()
                .Where(l => l.IdMaquina == idMaquina)
                .OrderByDescending(l => l.Horario)
                .Take(quantidade)
                .ToListAsync(ct);

            var alertas = await db.Alertas.AsNoTracking()
                .Where(a => a.IdMaquina == idMaquina)
                .OrderByDescending(a => a.Horario)
                .Take(quantidade)
                .ToListAsync(ct);

            var ultimoEvento = leituras.Select(l => (DateTime?)l.RecebidoEm)
                .Concat(alertas.Select(a => (DateTime?)a.RecebidoEm))
                .Max();

            return Results.Ok(new RelatorioMaquinaAssincrono(
                idMaquina,
                Modo: "assincrono",
                GeradoEm: DateTime.UtcNow,
                TempoRespostaMs: cronometro.ElapsedMilliseconds,
                UltimoEventoRecebidoEm: ultimoEvento,
                Leituras: leituras,
                Alertas: alertas,
                Observacao: Observacao));
        }
    }
}
