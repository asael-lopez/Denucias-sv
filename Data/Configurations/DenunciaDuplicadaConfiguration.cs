using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemasDenuncias.Models;

namespace SistemasDenuncias.Data.Configurations;

public class DenunciaDuplicadaConfiguration : IEntityTypeConfiguration<DenunciaDuplicada>
{
    public void Configure(EntityTypeBuilder<DenunciaDuplicada> builder)
    {
        builder.ToTable("DenunciasDuplicadas", table =>
            table.HasCheckConstraint("CK_DenunciasDuplicadas_Distintas", "[DenunciaOriginalId] <> [DenunciaDuplicadaId]"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Fecha).HasDefaultValueSql("SYSUTCDATETIME()");
        builder.HasIndex(x => new { x.DenunciaOriginalId, x.DenunciaDuplicadaId }).IsUnique();
        builder.HasOne(x => x.DenunciaOriginal).WithMany(x => x.Duplicadas)
            .HasForeignKey(x => x.DenunciaOriginalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.DenunciaRepetida).WithMany(x => x.DuplicadaDe)
            .HasForeignKey(x => x.DenunciaDuplicadaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Administrador).WithMany()
            .HasForeignKey(x => x.AdministradorId).OnDelete(DeleteBehavior.SetNull);
    }
}
