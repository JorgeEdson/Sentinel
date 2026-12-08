using Microsoft.EntityFrameworkCore;
using Sentinel.Analise.Preditiva.Modelos;

namespace Sentinel.Analise.Preditiva.Dados
{
    public class AnaliseDbContext(DbContextOptions<AnaliseDbContext> options) : DbContext(options)
    {
        public DbSet<AnalisePreditiva> Analises => Set<AnalisePreditiva>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<AnalisePreditiva>(e =>
            {
                e.ToTable("analises_preditivas");
                e.HasKey(x => x.Id);
                e.Property(x => x.IdMaquina).HasMaxLength(50).IsRequired();
                e.Property(x => x.Classificacao).HasConversion<string>().HasMaxLength(20);
                e.Property(x => x.Info).HasMaxLength(200);
                e.HasIndex(x => new { x.IdMaquina, x.Horario }).IsUnique();
            });
        }
    }
}
