namespace Sentinel.Simulador.Modelos
{
    public enum Cenario
    {
        Normal,
        Alerta,
        Critico,
        Aleatorio
    }

    public class MaquinaSimulada
    {
        public string Id { get; init; } = string.Empty;
        public Cenario Cenario { get; set; } = Cenario.Normal;
    }

    public record LeituraEnvio(string IdMaquina, string IdSensor, string TipoSensor, double Valor, DateTime Horario);

    public record TokenDto(string Token, DateTime ExpiraEm, string Perfil);

    public record ResumoMaquinaDto(string IdMaquina, int TotalLeituras, DateTime? UltimaLeitura, int TotalAlertas, int TotalCriticos);

    public record AnaliseDto(Guid Id, string IdMaquina, DateTime Horario, double Temperatura, double FluidoArrefecimento,
        double RotacaoMotor, string Classificacao, string Info);

    public record DestinoSaudeDto(string Nome, string Endereco, string Saude);

    public record ClusterSaudeDto(string Cluster, List<DestinoSaudeDto> Destinos);

    public record ResultadoEnvio(int Status, long DuracaoMs, string? Erro)
    {
        public bool Aceito => Status is >= 200 and < 300;
    }

    public record RespostaBruta(int Status, long DuracaoMs, string Corpo);

    public record EventoLog(DateTime Quando, string Nivel, string Texto);

    public class EstadoBackend
    {
        public List<ResumoMaquinaDto> Resumo { get; init; } = [];
        public List<AnaliseDto> Analises { get; init; } = [];
        public List<ClusterSaudeDto> Destinos { get; init; } = [];
        public DateTime? AtualizadoEm { get; init; }
        public string? Erro { get; init; }
    }
}
