namespace Sentinel.Relatorios.Sincrono
{
    public class AnaliseClient(HttpClient http)
    {
        public async Task<IReadOnlyList<AnaliseDto>> ListarAnalisesAsync(string idMaquina, int limite, CancellationToken ct) =>
            await http.GetFromJsonAsync<List<AnaliseDto>>(
                $"/analises?idMaquina={Uri.EscapeDataString(idMaquina)}&limite={limite}", ct) ?? [];
    }
}
