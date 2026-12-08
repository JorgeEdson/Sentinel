using Microsoft.EntityFrameworkCore;

namespace Sentinel.Relatorios.Assincrono
{
    public class RelatoriosDbContext(DbContextOptions<RelatoriosDbContext> options) : DbContext(options)
    {
        public DbSet<LeituraRecebida> Leituras => Set<LeituraRecebida>();
        public DbSet<AlertaRecebido> Alertas => Set<AlertaRecebido>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<LeituraRecebida>(e =>
            {
                e.ToTable("leituras_recebidas");
                e.HasKey(x => x.Id);
                e.Property(x => x.IdMaquina).HasMaxLength(50).IsRequired();
                e.Property(x => x.TipoSensor).HasMaxLength(30);
                e.HasIndex(x => new { x.IdMaquina, x.Horario });
            });

            modelBuilder.Entity<AlertaRecebido>(e =>
            {
                e.ToTable("alertas_recebidos");
                e.HasKey(x => x.Id);
                e.Property(x => x.IdMaquina).HasMaxLength(50).IsRequired();
                e.Property(x => x.Classificacao).HasMaxLength(20);
                e.HasIndex(x => new { x.IdMaquina, x.Horario });
            });
        }
    }
}
