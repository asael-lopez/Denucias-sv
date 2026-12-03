using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemasDenuncias.Models;

namespace SistemasDenuncias.Data.Configurations;

public class NotificacionConfiguration : IEntityTypeConfiguration<Notificacion>
{
    public void Configure(EntityTypeBuilder<Notificacion> b)
    {
        b.ToTable("Notificaciones");
        b.HasKey(x => x.Id);
        b.Property(x => x.Tipo).IsRequired().HasMaxLength(30);
        b.Property(x => x.Titulo).IsRequired().HasMaxLength(150);
        b.Property(x => x.Mensaje).IsRequired().HasMaxLength(1000);
        b.Property(x => x.Fecha).HasDefaultValueSql("SYSUTCDATETIME()");

        b.HasIndex(x => new { x.CiudadanoId, x.Leida });

        b.HasOne(x => x.Ciudadano)
            .WithMany()
            .HasForeignKey(x => x.CiudadanoId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne(x => x.Denuncia)
            .WithMany()
            .HasForeignKey(x => x.DenunciaId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
