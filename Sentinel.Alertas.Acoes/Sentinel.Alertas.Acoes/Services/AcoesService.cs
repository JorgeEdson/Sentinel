using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Sentinel.Alertas.Acoes.Dados;
using Sentinel.Alertas.Acoes.Modelos;
using Sentinel.Alertas.Acoes.Observabilidade;

namespace Sentinel.Alertas.Acoes.Services
{
    public class AcoesService
    {
        private readonly DbContextOptions<AlertasDbContext> _options;

        public AcoesService(IConfiguration configuration)
        {
            var connectionString = configuration.GetConnectionString("AlertasDb")
                ?? throw new InvalidOperationException("ConnectionStrings:AlertasDb não configurada.");

            _options = new DbContextOptionsBuilder<AlertasDbContext>()
                .UseNpgsql(connectionString)
                .Options;
        }

        public void GarantirBanco()
        {
            using var db = new AlertasDbContext(_options);
            db.Database.EnsureCreated();
        }

        public async Task RegistrarAsync(Acao acao)
        {
            using var activity = Telemetria.Fonte.StartActivity("registrar acao");
            activity?.SetTag("sentinel.id_alerta", acao.IdAlerta.ToString());

            await using var db = new AlertasDbContext(_options);
            db.Acoes.Add(acao);
            await db.SaveChangesAsync();
        }
    }
}
