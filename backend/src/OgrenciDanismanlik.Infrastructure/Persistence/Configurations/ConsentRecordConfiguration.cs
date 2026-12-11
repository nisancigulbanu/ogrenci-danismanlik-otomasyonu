using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Infrastructure.Identity;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class ConsentRecordConfiguration : IEntityTypeConfiguration<ConsentRecord>
{
    public void Configure(EntityTypeBuilder<ConsentRecord> builder)
    {
        builder.Property(c => c.UserId).HasMaxLength(450);
        builder.Property(c => c.Kind).HasConversion<string>().HasMaxLength(40);
        builder.Property(c => c.Version).HasMaxLength(20);

        // Hesap silinirse onay geçmişi de gider (hesap yalnızca yönetim işlemiyle silinir)
        builder.HasOne<AppUser>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
        // Öğrenci OBİS'ten kaldırılsa bile ispat kaybolmasın: bağlantı boşalır, satır kalır
        builder.HasOne(c => c.Student).WithMany().HasForeignKey(c => c.StudentId).OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(c => new { c.UserId, c.OccurredAt });
        builder.HasIndex(c => c.StudentId);
    }
}
