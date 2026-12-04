using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemasDenuncias.Models;

namespace SistemasDenuncias.Data.Configurations;

public class EvidenciaDenunciaConfiguration : IEntityTypeConfiguration<EvidenciaDenuncia>
{
    public void Configure(EntityTypeBuilder<EvidenciaDenuncia> builder)
    {
        builder.ToTable("EvidenciasDenuncia");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.NombreOriginal).HasMaxLength(255).IsRequired();
        builder.Property(x => x.NombreAlmacenado).HasMaxLength(80).IsRequired();
        builder.Property(x => x.ContentType).HasMaxLength(64).IsRequired();
        builder.Property(x => x.HashSha256).HasMaxLength(64).IsUnicode(false).IsRequired();
        builder.Property(x => x.Fecha).HasDefaultValueSql("SYSUTCDATETIME()");
        builder.HasIndex(x => x.DenunciaId);
        builder.HasOne(x => x.Denuncia).WithMany(x => x.Evidencias)
            .HasForeignKey(x => x.DenunciaId).OnDelete(DeleteBehavior.Cascade);
    }
}
