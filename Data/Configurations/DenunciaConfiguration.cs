using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemasDenuncias.Models;

namespace SistemasDenuncias.Data.Configurations;

public class DenunciaConfiguration : IEntityTypeConfiguration<Denuncia>
{
    public void Configure(EntityTypeBuilder<Denuncia> builder)
    {
        builder.ToTable("Denuncias");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Ticket).HasMaxLength(32).IsRequired();
        builder.HasIndex(x => x.Ticket).IsUnique();
        builder.HasIndex(x => new { x.EstadoId, x.FechaCreacion });
        builder.HasIndex(x => new { x.CiudadanoId, x.FechaCreacion });
        builder.Property(x => x.Descripcion).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Direccion).HasMaxLength(180).IsRequired();
        builder.Property(x => x.Referencia).HasMaxLength(180);
        builder.Property(x => x.Resultado).HasMaxLength(500);
        builder.Property(x => x.Latitud).HasPrecision(9, 6);
        builder.Property(x => x.Longitud).HasPrecision(9, 6);
        builder.Property(x => x.Eliminada).HasDefaultValue(false);
        builder.Property(x => x.FechaCreacion).HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.FechaActualizacion).HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasOne(x => x.Ciudadano).WithMany(x => x.Denuncias)
            .HasForeignKey(x => x.CiudadanoId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(x => x.Categoria).WithMany()
            .HasForeignKey(x => x.CategoriaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Estado).WithMany()
            .HasForeignKey(x => x.EstadoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Prioridad).WithMany()
            .HasForeignKey(x => x.PrioridadId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Departamento).WithMany()
            .HasForeignKey(x => x.DepartamentoId).OnDelete(DeleteBehavior.SetNull);
    }
}
