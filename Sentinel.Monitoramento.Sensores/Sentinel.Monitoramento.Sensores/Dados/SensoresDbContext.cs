using Microsoft.EntityFrameworkCore;
using Sentinel.Monitoramento.Sensores.Modelos;

namespace Sentinel.Monitoramento.Sensores.Dados
{
    public class SensoresDbContext(DbContextOptions<SensoresDbContext> options) : DbContext(options)
    {
        public DbSet<DadosSensor> DadosSensores => Set<DadosSensor>();
        public DbSet<MensagemOutbox> Outbox => Set<MensagemOutbox>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<DadosSensor>(e =>
            {
                e.ToTable("dados_sensores");
                e.HasKey(x => x.Id);
                e.Property(x => x.IdMaquina).HasMaxLength(50).IsRequired();
                e.Property(x => x.IdSensor).HasMaxLength(50).IsRequired();
                e.Property(x => x.TipoSensor).HasConversion<string>().HasMaxLength(30);
                e.HasIndex(x => new { x.IdMaquina, x.Horario });
            });

            modelBuilder.Entity<MensagemOutbox>(e =>
            {
                e.ToTable("outbox");
                e.HasKey(x => x.Id);
                e.Property(x => x.Tipo).HasMaxLength(100);
                e.Property(x => x.Exchange).HasMaxLength(100);
                e.Property(x => x.RoutingKey).HasMaxLength(100);
                e.Property(x => x.TraceParent).HasMaxLength(100);
                e.HasIndex(x => new { x.PublicadaEm, x.CriadaEm });
            });
        }
    }
}
