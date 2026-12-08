using Microsoft.EntityFrameworkCore;
using Sentinel.Alertas.Acoes.Modelos;

namespace Sentinel.Alertas.Acoes.Dados
{
    public class AlertasDbContext(DbContextOptions<AlertasDbContext> options) : DbContext(options)
    {
        public DbSet<Acao> Acoes => Set<Acao>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Acao>(e =>
            {
                e.ToTable("acoes");
                e.HasKey(x => x.Id);
                e.Property(x => x.Laudo).IsRequired();
                e.HasIndex(x => x.IdAlerta);
            });
        }
    }
}
