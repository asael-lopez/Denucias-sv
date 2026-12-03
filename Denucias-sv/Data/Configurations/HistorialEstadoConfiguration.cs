using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemasDenuncias.Models;

namespace SistemasDenuncias.Data.Configurations;

public class HistorialEstadoConfiguration : IEntityTypeConfiguration<HistorialEstado>
{
    public void Configure(EntityTypeBuilder<HistorialEstado> b)
    {
        b.ToTable("HistorialEstados");
        b.HasKey(x => x.Id);
        b.Property(x => x.EstadoAnterior).IsRequired().HasMaxLength(30);
        b.Property(x => x.EstadoNuevo).IsRequired().HasMaxLength(30);
        b.Property(x => x.Mensaje).HasMaxLength(500);
        b.Property(x => x.FechaCambio).HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => x.DenunciaId);

        b.HasOne(x => x.Denuncia)
            .WithMany(x => x.Historial)
            .HasForeignKey(x => x.DenunciaId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne(x => x.Administrador)
            .WithMany()
            .HasForeignKey(x => x.AdministradorId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
