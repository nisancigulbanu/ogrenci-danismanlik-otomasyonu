using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Application.Alerts;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class DepartmentAlertSettingsConfiguration : IEntityTypeConfiguration<DepartmentAlertSettings>
{
    public void Configure(EntityTypeBuilder<DepartmentAlertSettings> builder)
    {
        builder.HasKey(s => s.DepartmentId);
        builder.HasOne(s => s.Department).WithOne().HasForeignKey<DepartmentAlertSettings>(s => s.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);

        // Uygulamadaki doğrulama atlansa bile anlamsız eşik kaydedilemesin (sınırlar AlertRules ile aynı)
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_DepartmentAlertSettings_Gpa",
                $"[GpaThreshold] > 0 AND [GpaThreshold] <= {AlertRules.MaxGpaThreshold}");
            t.HasCheckConstraint("CK_DepartmentAlertSettings_AbsenceMargin",
                $"[AbsenceMarginWeeks] BETWEEN 0 AND {AlertRules.MaxAbsenceMarginWeeks}");
            t.HasCheckConstraint("CK_DepartmentAlertSettings_Repeat",
                $"[RepeatAttemptThreshold] BETWEEN {AlertRules.MinRepeatAttemptThreshold} AND {AlertRules.MaxRepeatAttemptThreshold}");
            t.HasCheckConstraint("CK_DepartmentAlertSettings_MissingCourses",
                $"[MissingCourseThreshold] BETWEEN 1 AND {AlertRules.MaxMissingCourseThreshold}");
        });
    }
}
