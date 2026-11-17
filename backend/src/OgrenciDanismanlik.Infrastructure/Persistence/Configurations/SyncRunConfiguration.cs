using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class SyncRunConfiguration : IEntityTypeConfiguration<SyncRun>
{
    public void Configure(EntityTypeBuilder<SyncRun> builder)
    {
        builder.Property(r => r.Source).HasMaxLength(50);
        builder.Property(r => r.ErrorMessage).HasMaxLength(2000);

        // "Son başarılı güncelleme" sorgusu için
        builder.HasIndex(r => new { r.Succeeded, r.FinishedAt });
    }
}
