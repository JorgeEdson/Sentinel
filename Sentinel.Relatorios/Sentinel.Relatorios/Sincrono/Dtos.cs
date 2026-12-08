namespace Sentinel.Relatorios.Sincrono
{
    public record LeituraDto(Guid Id, string IdMaquina, string IdSensor, string TipoSensor, double Valor, DateTime Horario);

    public record AnaliseDto(Guid Id, string IdMaquina, DateTime Horario, double Temperatura, double FluidoArrefecimento,
        double RotacaoMotor, string Classificacao, string Info);

    public record RelatorioMaquinaSincrono(
        string IdMaquina,
        string Modo,
        DateTime GeradoEm,
        long TempoRespostaMs,
        IReadOnlyDictionary<string, string> Fontes,
        IReadOnlyList<LeituraDto>? Leituras,
        IReadOnlyList<AnaliseDto>? Analises,
        IReadOnlyList<string> Avisos);
}
