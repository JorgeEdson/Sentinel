using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text.Json;
using Sentinel.Simulador.Modelos;

namespace Sentinel.Simulador.Servicos
{
    public class GatewayClient(IHttpClientFactory httpClientFactory, ILogger<GatewayClient> logger)
    {
        public const string NomeCliente = "gateway";
        public const string UsuarioPainel = "simulador-painel";

        private HttpClient http => httpClientFactory.CreateClient(NomeCliente);

        private static readonly JsonSerializerOptions JsonIndentado = new() { WriteIndented = true };

        private readonly ConcurrentDictionary<string, TokenDto> _tokens = new();

        public async Task<string> ObterTokenAsync(string usuario, string perfil, CancellationToken ct)
        {
            if (_tokens.TryGetValue(usuario, out var cache) && cache.ExpiraEm > DateTime.UtcNow.AddMinutes(5))
                return cache.Token;

            using var resposta = await http.PostAsJsonAsync("/auth/token", new { usuario, perfil }, ct);
            resposta.EnsureSuccessStatusCode();

            var token = await resposta.Content.ReadFromJsonAsync<TokenDto>(ct)
                        ?? throw new InvalidOperationException("O gateway não devolveu um token.");
            _tokens[usuario] = token;
            logger.LogInformation("Token de {Perfil} obtido para {Usuario}.", perfil, usuario);
            return token.Token;
        }

        public async Task<ResultadoEnvio> EnviarLeituraAsync(LeituraEnvio leitura, string usuarioDispositivo, CancellationToken ct)
        {
            var cronometro = Stopwatch.StartNew();
            try
            {
                var token = await ObterTokenAsync(usuarioDispositivo, "dispositivo", ct);

                using var requisicao = new HttpRequestMessage(HttpMethod.Post, "/api/leituras")
                {
                    Content = JsonContent.Create(leitura)
                };
                requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

                using var resposta = await http.SendAsync(requisicao, ct);
                return new ResultadoEnvio((int)resposta.StatusCode, cronometro.ElapsedMilliseconds, null);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                return new ResultadoEnvio(0, cronometro.ElapsedMilliseconds, ex.Message);
            }
        }

        public Task<List<ResumoMaquinaDto>?> ObterResumoAsync(CancellationToken ct) =>
            GetComoOperadorAsync<List<ResumoMaquinaDto>>("/api/relatorios/assincrono/maquinas", ct);

        public Task<List<AnaliseDto>?> ObterAnalisesAsync(int limite, CancellationToken ct) =>
            GetComoOperadorAsync<List<AnaliseDto>>($"/api/analises?limite={limite}", ct);

        public Task<List<ClusterSaudeDto>?> ObterSaudeDestinosAsync(CancellationToken ct) =>
            http.GetFromJsonAsync<List<ClusterSaudeDto>>("/health/destinos", ct);

        public async Task<RespostaBruta> ObterBrutoAsync(string caminho, CancellationToken ct)
        {
            var cronometro = Stopwatch.StartNew();
            try
            {
                var token = await ObterTokenAsync(UsuarioPainel, "operador", ct);
                using var requisicao = new HttpRequestMessage(HttpMethod.Get, caminho);
                requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

                using var resposta = await http.SendAsync(requisicao, ct);
                var corpo = await resposta.Content.ReadAsStringAsync(ct);
                return new RespostaBruta((int)resposta.StatusCode, cronometro.ElapsedMilliseconds, Formatar(corpo));
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                return new RespostaBruta(0, cronometro.ElapsedMilliseconds, ex.Message);
            }
        }

        private async Task<T?> GetComoOperadorAsync<T>(string caminho, CancellationToken ct)
        {
            var token = await ObterTokenAsync(UsuarioPainel, "operador", ct);
            using var requisicao = new HttpRequestMessage(HttpMethod.Get, caminho);
            requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            using var resposta = await http.SendAsync(requisicao, ct);
            resposta.EnsureSuccessStatusCode();
            return await resposta.Content.ReadFromJsonAsync<T>(ct);
        }

        private static string Formatar(string corpo)
        {
            if (string.IsNullOrWhiteSpace(corpo))
                return "(sem corpo)";
            try
            {
                using var documento = JsonDocument.Parse(corpo);
                return JsonSerializer.Serialize(documento.RootElement, JsonIndentado);
            }
            catch (JsonException)
            {
                return corpo;
            }
        }
    }
}
