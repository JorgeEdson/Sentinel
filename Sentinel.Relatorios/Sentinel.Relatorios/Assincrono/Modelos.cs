namespace Sentinel.Relatorios.Assincrono
{
    public record EventoDadosSensor(Guid Id, string IdMaquina, string TipoSensor, double Valor, DateTime Horario);

    public record EventoAlerta(Guid Id, string IdMaquina, string Classificacao, string Mensagem, DateTime Horario);

    public class LeituraRecebida
    {
        public Guid Id { get; set; }
        public string IdMaquina { get; set; } = string.Empty;
        public string TipoSensor { get; set; } = string.Empty;
        public double Valor { get; set; }
        public DateTime Horario { get; set; }
        public DateTime RecebidoEm { get; set; }
    }

    public class AlertaRecebido
    {
        public Guid Id { get; set; }
        public string IdMaquina { get; set; } = string.Empty;
        public string Classificacao { get; set; } = string.Empty;
        public string Mensagem { get; set; } = string.Empty;
        public DateTime Horario { get; set; }
        public DateTime RecebidoEm { get; set; }
    }

    public record ResumoMaquina(string IdMaquina, int TotalLeituras, DateTime? UltimaLeitura, int TotalAlertas, int TotalCriticos);

    public record RelatorioMaquinaAssincrono(
        string IdMaquina,
        string Modo,
        DateTime GeradoEm,
        long TempoRespostaMs,
        DateTime? UltimoEventoRecebidoEm,
        IReadOnlyList<LeituraRecebida> Leituras,
        IReadOnlyList<AlertaRecebido> Alertas,
        string Observacao);
}
