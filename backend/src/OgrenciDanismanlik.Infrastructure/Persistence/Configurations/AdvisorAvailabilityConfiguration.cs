using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class AdvisorAvailabilityConfiguration : IEntityTypeConfiguration<AdvisorAvailability>
{
    public void Configure(EntityTypeBuilder<AdvisorAvailability> builder)
    {
        // Gün adı okunabilir olsun diye metin olarak saklanır ("Monday")
        builder.Property(a => a.DayOfWeek).HasConversion<string>().HasMaxLength(10);

        // Terms ile aynı biçim: "2026-2027"; dönem türü Terms'teki gibi metin ("Fall", "Spring")
        builder.Property(a => a.AcademicYear).HasMaxLength(9);

        builder.HasIndex(a => new { a.AdvisorId, a.AcademicYear, a.Season, a.DayOfWeek });

        builder.HasOne(a => a.Advisor)
            .WithMany()
            .HasForeignKey(a => a.AdvisorId)
            .OnDelete(DeleteBehavior.Restrict);

        // Diğer kurallar (hafta içi, 08–20, dilim ızgarası, çakışmama) AppointmentRules.ValidateAvailability'dedir
        builder.ToTable(t => t.HasCheckConstraint("CK_AdvisorAvailabilities_Times", "[EndTime] > [StartTime]"));
    }
}
