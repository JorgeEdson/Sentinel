using Microsoft.Extensions.Configuration;
using Sentinel.Alertas.Acoes.Observabilidade;
using Sentinel.Alertas.Acoes.Services;

namespace Sentinel.Alertas.Acoes
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();

            try
            {
                var configuration = new ConfigurationBuilder()
                    .SetBasePath(AppContext.BaseDirectory)
                    .AddJsonFile("appsettings.json", optional: false)
                    .Build();

                using var tracerProvider = Telemetria.Iniciar(configuration);

                var acoesService = new AcoesService(configuration);
                acoesService.GarantirBanco();

                using var rabbitMQService = new RabbitMQService(configuration);

                Application.Run(new Principal(rabbitMQService, acoesService));
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Não foi possível iniciar o painel de alertas.\n\n{ex.Message}\n\n" +
                    "Verifique se o docker compose está rodando (RabbitMQ e postgres-alertas).",
                    "Sentinel - Alertas e Ações", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
