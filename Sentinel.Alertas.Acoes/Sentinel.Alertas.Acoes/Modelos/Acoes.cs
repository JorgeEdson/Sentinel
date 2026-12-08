namespace Sentinel.Alertas.Acoes.Modelos
{
    public class Acao
    {
        public Guid Id { get; set; }
        public Guid IdAlerta { get; set; }
        public string Laudo { get; set; } = string.Empty;
        public DateTime Horario { get; set; }
    }
}
