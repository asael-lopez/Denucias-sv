using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemasDenuncias.Models;

namespace SistemasDenuncias.Data.Configurations;

public class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> b)
    {
        b.Property(x => x.Dui).IsRequired().HasMaxLength(10).IsUnicode(false);
        b.Property(x => x.NombreCompleto).IsRequired().HasMaxLength(120);
        b.Property(x => x.Categoria).HasMaxLength(60);
        b.Property(x => x.FechaRegistro).HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => x.Dui).IsUnique();
        b.HasIndex(x => x.NormalizedEmail).IsUnique();
    }
}
