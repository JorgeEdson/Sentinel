using System.Diagnostics;
using Sentinel.Simulador.Modelos;
using Sentinel.Simulador.Observabilidade;

namespace Sentinel.Simulador.Servicos
{
    public class ServicoSimulacao(GatewayClient gateway, EstadoSimulacao estado)
    {
        public async Task EnviarGrupoAsync(string idMaquina, Cenario cenario, CancellationToken ct)
        {
            var (leituras, aplicado) = GeradorLeituras.Gerar(idMaquina, cenario, GeradorLeituras.HorarioAtual());

            using var activity = Telemetria.Fonte.StartActivity($"simular leituras {idMaquina}");
            activity?.SetTag("sentinel.maquina", idMaquina);
            activity?.SetTag("sentinel.cenario", aplicado.ToString());

            var usuario = $"sensor-{idMaquina.ToLowerInvariant()}";
            var resultados = await Task.WhenAll(leituras.Select(l => gateway.EnviarLeituraAsync(l, usuario, ct)));

            foreach (var resultado in resultados)
                estado.RegistrarEnvio(resultado);

            var valores = string.Join(" | ", leituras.Select(l => $"{Abreviar(l.TipoSensor)} {l.Valor}"));
            var status = string.Join("/", resultados.Select(r => r.Status == 0 ? "erro" : r.Status.ToString()));
            var nivel = resultados.All(r => r.Aceito) ? "ok" : resultados.Any(r => r.Status == 429) ? "aviso" : "erro";

            estado.Registrar(nivel, $"{idMaquina} [{aplicado}] {valores} → {status} em {resultados.Max(r => r.DuracaoMs)} ms"
                + (resultados.FirstOrDefault(r => r.Erro is not null)?.Erro is { } erro ? $" ({erro})" : ""));
        }

        public async Task RajadaAsync(int grupos, CancellationToken ct)
        {
            using var activity = Telemetria.Fonte.StartActivity("rajada de leituras");
            const string maquina = "MAQ-RAJADA";
            var inicio = GeradorLeituras.HorarioAtual();
            var resultados = new List<ResultadoEnvio>();

            estado.Registrar("info", $"Rajada iniciada: {grupos} grupos ({grupos * 3} requisições) do dispositivo sensor-maq-rajada.");

            for (var i = 0; i < grupos; i++)
            {
                var (leituras, _) = GeradorLeituras.Gerar(maquina, Cenario.Normal, inicio.AddSeconds(-i));
                var lote = await Task.WhenAll(leituras.Select(l => gateway.EnviarLeituraAsync(l, "sensor-maq-rajada", ct)));
                foreach (var r in lote)
                {
                    estado.RegistrarEnvio(r);
                    resultados.Add(r);
                }
            }

            var aceitas = resultados.Count(r => r.Aceito);
            var limitadas = resultados.Count(r => r.Status == 429);
            estado.Registrar(limitadas > 0 ? "aviso" : "ok",
                $"Rajada concluída: {aceitas} aceitas, {limitadas} barradas pelo rate limit (429), {resultados.Count - aceitas - limitadas} outras.");
        }

        private static string Abreviar(string tipo) => tipo switch
        {
            "Temperatura" => "T",
            "FluidoArrefecimento" => "F",
            "RotacaoMotor" => "R",
            _ => tipo
        };
    }
}
