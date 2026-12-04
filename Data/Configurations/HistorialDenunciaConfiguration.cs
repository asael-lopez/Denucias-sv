using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemasDenuncias.Models;

namespace SistemasDenuncias.Data.Configurations;

public class HistorialDenunciaConfiguration : IEntityTypeConfiguration<HistorialDenuncia>
{
    public void Configure(EntityTypeBuilder<HistorialDenuncia> builder)
    {
        builder.ToTable("HistorialDenuncias");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Tipo).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Detalle).HasMaxLength(500).IsRequired();
        builder.Property(x => x.ActorNombre).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Fecha).HasDefaultValueSql("SYSUTCDATETIME()");
        builder.HasIndex(x => new { x.DenunciaId, x.Fecha });
        builder.HasOne(x => x.Denuncia).WithMany(x => x.Historial)
            .HasForeignKey(x => x.DenunciaId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Estado).WithMany().HasForeignKey(x => x.EstadoId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(x => x.Prioridad).WithMany().HasForeignKey(x => x.PrioridadId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(x => x.Departamento).WithMany().HasForeignKey(x => x.DepartamentoId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(x => x.Ciudadano).WithMany().HasForeignKey(x => x.CiudadanoId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(x => x.Administrador).WithMany().HasForeignKey(x => x.AdministradorId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
