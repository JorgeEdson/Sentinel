namespace Sentinel.Alertas.Acoes.Modelos
{
    public class Alerta
    {
        public Guid Id { get; set; }
        public Guid IdAnalise { get; set; }
        public string IdMaquina { get; set; } = string.Empty;
        public string Classificacao { get; set; } = string.Empty;
        public string Mensagem { get; set; } = string.Empty;
        public DateTime Horario { get; set; }
    }
}
