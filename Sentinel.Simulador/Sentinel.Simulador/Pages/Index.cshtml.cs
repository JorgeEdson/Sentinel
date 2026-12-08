using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Sentinel.Simulador.Modelos;
using Sentinel.Simulador.Servicos;

namespace Sentinel.Simulador.Pages
{
    public class IndexModel(EstadoSimulacao estado, ServicoSimulacao simulador) : PageModel
    {
        public EstadoSimulacao Estado => estado;

        public void OnGet() { }

        public JsonResult OnGetEstado() => new(estado.Foto());

        public JsonResult OnPostIniciar()
        {
            estado.Iniciar();
            return Sucesso();
        }

        public JsonResult OnPostParar()
        {
            estado.Parar();
            return Sucesso();
        }

        public JsonResult OnPostConfigurar(int quantidade, int intervaloSegundos)
        {
            estado.Configurar(quantidade, intervaloSegundos * 1000);
            return Sucesso();
        }

        public JsonResult OnPostCenario(string idMaquina, Cenario cenario)
        {
            estado.DefinirCenario(idMaquina, cenario);
            return Sucesso();
        }

        public async Task<JsonResult> OnPostEnviarAgoraAsync(string idMaquina, Cenario cenario)
        {
            await simulador.EnviarGrupoAsync(idMaquina, cenario, HttpContext.RequestAborted);
            return Sucesso();
        }

        public JsonResult OnPostRajada(int grupos)
        {
            _ = Task.Run(() => simulador.RajadaAsync(Math.Clamp(grupos, 1, 100), CancellationToken.None));
            return Sucesso();
        }

        public JsonResult OnPostZerar()
        {
            estado.ZerarContadores();
            return Sucesso();
        }

        private static JsonResult Sucesso() => new(new { ok = true });
    }
}
