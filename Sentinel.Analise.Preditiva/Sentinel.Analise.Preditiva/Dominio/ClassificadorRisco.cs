using Sentinel.Analise.Preditiva.Modelos;

namespace Sentinel.Analise.Preditiva.Dominio
{
    public static class ClassificadorRisco
    {
        public static AnalisePreditiva Analisar(IReadOnlyCollection<DadosSensor> leituras)
        {
            var temperatura = Valor(leituras, TipoSensor.Temperatura);
            var fluido = Valor(leituras, TipoSensor.FluidoArrefecimento);
            var rotacao = Valor(leituras, TipoSensor.RotacaoMotor);

            var classificacao = Classificar(temperatura, fluido, rotacao);
            var primeira = leituras.First();

            return new AnalisePreditiva
            {
                Id = Guid.CreateVersion7(),
                IdMaquina = primeira.IdMaquina,
                Horario = primeira.Horario,
                Temperatura = temperatura,
                FluidoArrefecimento = fluido,
                RotacaoMotor = rotacao,
                Classificacao = classificacao,
                Info = classificacao switch
                {
                    Classificacao.Critico => "Dados críticos",
                    Classificacao.Alerta => "Dados em alerta",
                    _ => "Dados normais"
                }
            };
        }

        public static Classificacao Classificar(double temperatura, double fluido, double rotacao) =>
            temperatura > 80 || fluido < 20 || rotacao < 1000 ? Classificacao.Critico :
            temperatura > 70 || fluido < 30 || rotacao < 1500 ? Classificacao.Alerta :
            Classificacao.Normal;

        public static string MensagemAlerta(AnalisePreditiva analise)
        {
            var prefixo = analise.Classificacao == Classificacao.Critico
                ? $"ALERTA CRÍTICO: Máquina {analise.IdMaquina} em condições críticas!"
                : $"ALERTA: Máquina {analise.IdMaquina} em alerta.";

            return $"{prefixo} Temperatura: {analise.Temperatura}°C, Fluido: {analise.FluidoArrefecimento}%, Rotação: {analise.RotacaoMotor} RPM.";
        }

        private static double Valor(IEnumerable<DadosSensor> leituras, TipoSensor tipo) =>
            leituras.FirstOrDefault(l => l.TipoSensor == tipo)?.Valor ?? 0;
    }
}
