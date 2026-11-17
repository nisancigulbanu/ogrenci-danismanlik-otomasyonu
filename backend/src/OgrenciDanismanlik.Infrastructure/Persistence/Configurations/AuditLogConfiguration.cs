using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.Property(l => l.UserId).HasMaxLength(450);
        builder.Property(l => l.Action).HasMaxLength(100);
        builder.Property(l => l.EntityType).HasMaxLength(100);
        builder.Property(l => l.EntityId).HasMaxLength(100);
        builder.Property(l => l.IpAddress).HasMaxLength(45);
        builder.Property(l => l.Details).HasMaxLength(2000);

        builder.HasIndex(l => l.OccurredAt);
        builder.HasIndex(l => new { l.EntityType, l.EntityId });
    }
}
