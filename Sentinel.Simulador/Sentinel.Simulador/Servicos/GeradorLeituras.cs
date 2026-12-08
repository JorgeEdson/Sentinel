using Sentinel.Simulador.Modelos;

namespace Sentinel.Simulador.Servicos
{
    public static class GeradorLeituras
    {
        public static (IReadOnlyList<LeituraEnvio> Leituras, Cenario CenarioAplicado) Gerar(string idMaquina, Cenario cenario, DateTime horario)
        {
            var aplicado = cenario == Cenario.Aleatorio ? Sortear() : cenario;

            var temperatura = Faixa(55, 68);
            var fluido = Faixa(40, 85);
            var rotacao = Faixa(1800, 3200);

            var variavel = Random.Shared.Next(3);
            switch (aplicado)
            {
                case Cenario.Alerta:
                    if (variavel == 0) temperatura = Faixa(71, 79);
                    else if (variavel == 1) fluido = Faixa(21, 29);
                    else rotacao = Faixa(1050, 1450);
                    break;

                case Cenario.Critico:
                    if (variavel == 0) temperatura = Faixa(82, 98);
                    else if (variavel == 1) fluido = Faixa(5, 18);
                    else rotacao = Faixa(400, 950);
                    break;
            }

            var sufixo = idMaquina.Replace("MAQ-", "");
            IReadOnlyList<LeituraEnvio> leituras =
            [
                new(idMaquina, $"TEMP-{sufixo}", "Temperatura", temperatura, horario),
                new(idMaquina, $"FLUI-{sufixo}", "FluidoArrefecimento", fluido, horario),
                new(idMaquina, $"ROT-{sufixo}", "RotacaoMotor", rotacao, horario)
            ];
            return (leituras, aplicado);
        }

        public static DateTime HorarioAtual()
        {
            var agora = DateTime.UtcNow;
            return new DateTime(agora.Ticks - agora.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc);
        }

        private static Cenario Sortear() => Random.Shared.Next(100) switch
        {
            < 70 => Cenario.Normal,
            < 90 => Cenario.Alerta,
            _ => Cenario.Critico
        };

        private static double Faixa(double minimo, double maximo) =>
            Math.Round(minimo + Random.Shared.NextDouble() * (maximo - minimo), 1);
    }
}
