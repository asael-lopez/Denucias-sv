using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemasDenuncias.Models;

namespace SistemasDenuncias.Data.Configurations;

public class AuditoriaEventoConfiguration : IEntityTypeConfiguration<AuditoriaEvento>
{
    public void Configure(EntityTypeBuilder<AuditoriaEvento> b)
    {
        b.ToTable("AuditoriaEventos");
        b.HasKey(x => x.Id);
        b.Property(x => x.RolUsuario).HasMaxLength(30);
        b.Property(x => x.Accion).IsRequired().HasMaxLength(80);
        b.Property(x => x.Entidad).IsRequired().HasMaxLength(80);
        b.Property(x => x.EntidadId).HasMaxLength(100);
        b.Property(x => x.IpHash).IsRequired().HasMaxLength(64).IsUnicode(false);
        b.Property(x => x.FechaUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => x.FechaUtc);
        b.HasIndex(x => x.Accion);
    }
}
