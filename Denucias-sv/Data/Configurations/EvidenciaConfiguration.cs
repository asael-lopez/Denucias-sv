using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemasDenuncias.Models;

namespace SistemasDenuncias.Data.Configurations;

public class EvidenciaConfiguration : IEntityTypeConfiguration<Evidencia>
{
    public void Configure(EntityTypeBuilder<Evidencia> b)
    {
        b.ToTable("Evidencias");
        b.HasKey(x => x.Id);
        b.Property(x => x.NombreArchivo).IsRequired().HasMaxLength(255);
        b.Property(x => x.RutaArchivo).IsRequired().HasMaxLength(500);
        b.Property(x => x.ContentType).IsRequired().HasMaxLength(100);
        b.Property(x => x.FechaCreacion).HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => x.DenunciaId);

        b.HasOne(x => x.Denuncia)
            .WithMany(x => x.Evidencias)
            .HasForeignKey(x => x.DenunciaId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
