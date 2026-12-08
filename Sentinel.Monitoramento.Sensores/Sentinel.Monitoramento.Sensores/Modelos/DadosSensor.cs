namespace Sentinel.Monitoramento.Sensores.Modelos
{
    public class DadosSensor
    {
        public Guid Id { get; set; }
        public string IdMaquina { get; set; } = string.Empty;
        public string IdSensor { get; set; } = string.Empty;
        public TipoSensor TipoSensor { get; set; }
        public double Valor { get; set; }
        public DateTime Horario { get; set; }
    }

    public enum TipoSensor
    {
        Temperatura,
        FluidoArrefecimento,
        RotacaoMotor
    }
}
