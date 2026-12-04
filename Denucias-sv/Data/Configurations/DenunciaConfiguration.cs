using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemasDenuncias.Models;

namespace SistemasDenuncias.Data.Configurations;

public class DenunciaConfiguration : IEntityTypeConfiguration<Denuncia>
{
    public void Configure(EntityTypeBuilder<Denuncia> b)
    {
        b.ToTable("Denuncias");
        b.HasKey(x => x.Id);
        b.Property(x => x.Ticket).IsRequired().HasMaxLength(20).IsUnicode(false);
        b.Property(x => x.Categoria).IsRequired().HasMaxLength(60);
        b.Property(x => x.Descripcion).IsRequired().HasMaxLength(500);
        b.Property(x => x.Direccion).IsRequired().HasMaxLength(180);
        b.Property(x => x.DireccionAutomatica).HasMaxLength(300);
        b.Property(x => x.Referencia).HasMaxLength(180);
        b.Property(x => x.Latitud).HasPrecision(9, 6);
        b.Property(x => x.Longitud).HasPrecision(9, 6);
        b.Property(x => x.Estado).IsRequired().HasMaxLength(30);
        b.Property(x => x.Prioridad).IsRequired().HasMaxLength(20);
        b.Property(x => x.Departamento).HasMaxLength(80);
        b.Property(x => x.Resultado).HasMaxLength(500);
        b.Property(x => x.MotivoNegacion).HasMaxLength(500);
        b.Property(x => x.FechaCreacion).HasDefaultValueSql("SYSUTCDATETIME()");

        b.HasIndex(x => x.Ticket).IsUnique();
        b.HasIndex(x => x.Estado);
        b.HasIndex(x => x.Categoria);
        b.HasIndex(x => x.CiudadanoId);
        b.HasIndex(x => new { x.Latitud, x.Longitud });

        b.HasOne(x => x.Ciudadano)
            .WithMany()
            .HasForeignKey(x => x.CiudadanoId)
            .OnDelete(DeleteBehavior.SetNull);

        b.HasOne(x => x.CreadaPorAdministrador)
            .WithMany()
            .HasForeignKey(x => x.CreadaPorAdministradorId)
            .OnDelete(DeleteBehavior.SetNull);

        b.HasOne(x => x.DenunciaOriginal)
            .WithMany(x => x.Duplicados)
            .HasForeignKey(x => x.DenunciaOriginalId)
            .OnDelete(DeleteBehavior.NoAction);

        b.HasOne(x => x.DenunciaPrincipal)
            .WithMany(x => x.DenunciasPrincipales)
            .HasForeignKey(x => x.DenunciaPrincipalId)
            .OnDelete(DeleteBehavior.NoAction);

        // NoAction (no SetNull): SQL Server no admite dos rutas de cascada
        // Denuncias -> Administradores. CreadaPorAdministradorId ya usa SetNull,
        // por lo que este segundo FK debe ser NO ACTION para evitar el error 1785.
        b.HasOne(x => x.NegadaPorAdministrador)
            .WithMany()
            .HasForeignKey(x => x.NegadaPorAdminId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
