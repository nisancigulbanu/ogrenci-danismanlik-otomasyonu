using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Application.Settings;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class DepartmentSettingsConfiguration : IEntityTypeConfiguration<DepartmentSettings>
{
    public void Configure(EntityTypeBuilder<DepartmentSettings> builder)
    {
        builder.HasKey(s => s.DepartmentId);
        builder.HasOne(s => s.Department).WithOne().HasForeignKey<DepartmentSettings>(s => s.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);

        // Uygulamadaki doğrulama atlansa bile anlamsız değer kaydedilemesin (sınırlar DepartmentSettingsRules ile aynı)
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_DepartmentSettings_Gpa",
                $"[GpaThreshold] > 0 AND [GpaThreshold] <= {DepartmentSettingsRules.MaxGpaThreshold}");
            t.HasCheckConstraint("CK_DepartmentSettings_GraduationEcts",
                $"[GraduationEcts] BETWEEN 1 AND {DepartmentSettingsRules.MaxGraduationEcts}");
        });
    }
}
