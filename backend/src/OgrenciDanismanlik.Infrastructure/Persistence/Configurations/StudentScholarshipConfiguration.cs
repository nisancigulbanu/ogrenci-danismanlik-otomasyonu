using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Application.InfoForms;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class StudentScholarshipConfiguration : IEntityTypeConfiguration<StudentScholarship>
{
    public void Configure(EntityTypeBuilder<StudentScholarship> builder)
    {
        builder.Property(s => s.InstitutionName).HasMaxLength(ScholarshipRules.InstitutionNameMaxLength);
        builder.Property(s => s.MonthlyAmount).HasPrecision(12, 2);

        builder.HasOne(s => s.Student)
            .WithMany()
            .HasForeignKey(s => s.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        // Aynı sütunda iki indeks olduğu için ikisi de adlandırılır
        builder.HasIndex(s => s.StudentId, "IX_StudentScholarships_StudentId");

        // KYK Bursu ve KYK Öğrenim Kredisi aynı anda seçilemez: öğrenci başına en fazla bir KYK satırı (veritabanı da korur)
        builder.HasIndex(s => s.StudentId, "UX_StudentScholarships_OneKykPerStudent")
            .IsUnique()
            .HasFilter("[Type] IN (N'KykScholarship', N'KykLoan')");

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_StudentScholarships_MonthlyAmount", "[MonthlyAmount] > 0");
            t.HasCheckConstraint("CK_StudentScholarships_InstitutionName",
                "([Type] = N'Other' AND [InstitutionName] IS NOT NULL) OR ([Type] <> N'Other' AND [InstitutionName] IS NULL)");
        });
    }
}
