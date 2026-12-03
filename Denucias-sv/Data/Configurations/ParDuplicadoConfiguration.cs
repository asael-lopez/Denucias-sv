using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemasDenuncias.Models;

namespace SistemasDenuncias.Data.Configurations;

public class ParDuplicadoConfiguration : IEntityTypeConfiguration<ParDuplicado>
{
    public void Configure(EntityTypeBuilder<ParDuplicado> b)
    {
        b.ToTable("ParesDuplicados");
        b.HasKey(x => x.Id);
        b.Property(x => x.Puntaje).IsRequired();
        b.Property(x => x.DistanciaMetros).IsRequired();
        b.Property(x => x.Estado).IsRequired().HasMaxLength(20);
        b.Property(x => x.Origen).IsRequired().HasMaxLength(20);
        b.Property(x => x.FechaDeteccion).HasDefaultValueSql("SYSUTCDATETIME()");

        b.HasIndex(x => new { x.DenunciaAId, x.DenunciaBId }).IsUnique();
        b.HasIndex(x => x.Estado);

        b.HasOne(x => x.DenunciaA)
            .WithMany()
            .HasForeignKey(x => x.DenunciaAId)
            .OnDelete(DeleteBehavior.NoAction);

        b.HasOne(x => x.DenunciaB)
            .WithMany()
            .HasForeignKey(x => x.DenunciaBId)
            .OnDelete(DeleteBehavior.NoAction);

        b.HasOne(x => x.ResueltoPorAdministrador)
            .WithMany()
            .HasForeignKey(x => x.ResueltoPorAdminId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
