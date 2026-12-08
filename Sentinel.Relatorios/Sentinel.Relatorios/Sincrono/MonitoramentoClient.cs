namespace Sentinel.Relatorios.Sincrono
{
    public class MonitoramentoClient(HttpClient http)
    {
        public async Task<IReadOnlyList<LeituraDto>> ListarLeiturasAsync(string idMaquina, int limite, CancellationToken ct) =>
            await http.GetFromJsonAsync<List<LeituraDto>>(
                $"/leituras?idMaquina={Uri.EscapeDataString(idMaquina)}&limite={limite}", ct) ?? [];
    }
}
