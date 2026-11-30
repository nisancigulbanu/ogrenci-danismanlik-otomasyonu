using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class ScholarshipScoringSettingsConfiguration : IEntityTypeConfiguration<ScholarshipScoringSettings>
{
    public void Configure(EntityTypeBuilder<ScholarshipScoringSettings> builder)
    {
        builder.HasKey(s => s.DepartmentId);
        builder.HasOne(s => s.Department).WithOne().HasForeignKey<ScholarshipScoringSettings>(s => s.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);

        // Varsayılan decimal hassasiyeti (3,2) GANO içindir; asgari ücret TL tutarıdır
        builder.Property(s => s.NetMinimumWage).HasPrecision(12, 2);

        // Uygulamadaki doğrulama atlansa bile anlamsız ayar kaydedilemesin
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_ScholarshipScoringSettings_Threshold", "[NeedThreshold] BETWEEN 0 AND 100");
            t.HasCheckConstraint("CK_ScholarshipScoringSettings_IncomeBands",
                "[IncomeBand1Percent] > 0 AND [IncomeBand1Percent] < [IncomeBand2Percent] AND [IncomeBand2Percent] < [IncomeBand3Percent] AND [IncomeBand3Percent] < [IncomeBand4Percent]");
            t.HasCheckConstraint("CK_ScholarshipScoringSettings_Wage", "[NetMinimumWage] IS NULL OR [NetMinimumWage] > 0");
        });
    }
}
