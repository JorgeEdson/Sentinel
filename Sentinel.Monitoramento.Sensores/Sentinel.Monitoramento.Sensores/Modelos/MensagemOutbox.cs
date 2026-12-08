namespace Sentinel.Monitoramento.Sensores.Modelos
{
    public class MensagemOutbox
    {
        public Guid Id { get; set; }
        public string Tipo { get; set; } = string.Empty;
        public string Exchange { get; set; } = string.Empty;
        public string RoutingKey { get; set; } = string.Empty;
        public string Conteudo { get; set; } = string.Empty;
        public string? TraceParent { get; set; }
        public DateTime CriadaEm { get; set; }
        public DateTime? PublicadaEm { get; set; }
        public int Tentativas { get; set; }
        public string? UltimoErro { get; set; }
    }
}
