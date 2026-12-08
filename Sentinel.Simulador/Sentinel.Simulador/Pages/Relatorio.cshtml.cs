using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Sentinel.Simulador.Modelos;
using Sentinel.Simulador.Servicos;

namespace Sentinel.Simulador.Pages
{
    public class RelatorioModel(GatewayClient gateway, EstadoSimulacao estado) : PageModel
    {
        [BindProperty(SupportsGet = true)]
        public string? Maquina { get; set; }

        public IReadOnlyList<MaquinaSimulada> Maquinas { get; private set; } = [];
        public RespostaBruta? Sincrono { get; private set; }
        public RespostaBruta? Assincrono { get; private set; }

        public IReadOnlyList<string> Avisos { get; private set; } = [];
        public IReadOnlyDictionary<string, string> Fontes { get; private set; } = new Dictionary<string, string>();
        public string? UltimoEvento { get; private set; }

        public async Task OnGetAsync(CancellationToken ct)
        {
            Maquinas = estado.Maquinas();
            if (string.IsNullOrWhiteSpace(Maquina))
                return;

            var id = Uri.EscapeDataString(Maquina);

            var sincrono = gateway.ObterBrutoAsync($"/api/relatorios/sincrono/maquinas/{id}", ct);
            var assincrono = gateway.ObterBrutoAsync($"/api/relatorios/assincrono/maquinas/{id}", ct);
            Sincrono = await sincrono;
            Assincrono = await assincrono;

            ExtrairDestaques();
        }

        private void ExtrairDestaques()
        {
            try
            {
                using var doc = JsonDocument.Parse(Sincrono!.Corpo);
                if (doc.RootElement.TryGetProperty("avisos", out var avisos))
                    Avisos = avisos.EnumerateArray().Select(a => a.GetString() ?? "").ToList();
                if (doc.RootElement.TryGetProperty("fontes", out var fontes))
                    Fontes = fontes.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString() ?? "");
            }
            catch (Exception) {  }

            try
            {
                using var doc = JsonDocument.Parse(Assincrono!.Corpo);
                if (doc.RootElement.TryGetProperty("ultimoEventoRecebidoEm", out var ultimo) && ultimo.ValueKind == JsonValueKind.String)
                    UltimoEvento = ultimo.GetDateTime().ToLocalTime().ToString("HH:mm:ss");
            }
            catch (Exception) { }
        }
    }
}
