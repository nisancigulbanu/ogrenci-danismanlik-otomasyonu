using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

/// <summary>4 sistem rolü migration ile her ortamda oluşturulur. Id'ler sabittir, değiştirilmemeli.</summary>
public class RoleSeedConfiguration : IEntityTypeConfiguration<IdentityRole>
{
    public void Configure(EntityTypeBuilder<IdentityRole> builder)
    {
        builder.HasData(
            Role("b6a1c0de-0001-4c1e-9a10-000000000001", Roles.Student),
            Role("b6a1c0de-0002-4c1e-9a10-000000000002", Roles.Advisor),
            Role("b6a1c0de-0003-4c1e-9a10-000000000003", Roles.DepartmentAdmin),
            Role("b6a1c0de-0004-4c1e-9a10-000000000004", Roles.SystemAdmin));
    }

    private static IdentityRole Role(string id, string name) => new()
    {
        Id = id,
        Name = name,
        NormalizedName = name.ToUpperInvariant(),
        ConcurrencyStamp = id
    };
}
