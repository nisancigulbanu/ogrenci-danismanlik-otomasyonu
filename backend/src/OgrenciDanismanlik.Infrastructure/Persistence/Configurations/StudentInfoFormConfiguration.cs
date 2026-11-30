using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Application.InfoForms;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class StudentInfoFormConfiguration : IEntityTypeConfiguration<StudentInfoForm>
{
    public void Configure(EntityTypeBuilder<StudentInfoForm> builder)
    {
        // Her öğrencinin en fazla bir formu: birincil anahtar aynı zamanda Students'a yabancı anahtar
        builder.HasKey(f => f.StudentId);
        builder.HasOne(f => f.Student)
            .WithOne()
            .HasForeignKey<StudentInfoForm>(f => f.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(f => f.MobilePhone).HasMaxLength(InfoFormRules.PhoneMaxLength);
        builder.Property(f => f.PersonalEmail).HasMaxLength(InfoFormRules.EmailMaxLength);
        builder.Property(f => f.CurrentAddress).HasMaxLength(InfoFormRules.AddressMaxLength);
        builder.Property(f => f.HighSchool).HasMaxLength(InfoFormRules.ShortTextMaxLength);
        builder.Property(f => f.ForeignLanguages).HasMaxLength(InfoFormRules.ShortTextMaxLength);
        builder.Property(f => f.Hobbies).HasMaxLength(InfoFormRules.DescriptionMaxLength);
        builder.Property(f => f.DisabilityDescription).HasMaxLength(InfoFormRules.DescriptionMaxLength);
        builder.Property(f => f.UnreportedHealthIssueDescription).HasMaxLength(InfoFormRules.DescriptionMaxLength);
        builder.Property(f => f.ChronicConditionDescription).HasMaxLength(InfoFormRules.DescriptionMaxLength);
        builder.Property(f => f.MotherFullName).HasMaxLength(InfoFormRules.NameMaxLength);
        builder.Property(f => f.MotherPhone).HasMaxLength(InfoFormRules.PhoneMaxLength);
        builder.Property(f => f.MotherOccupation).HasMaxLength(InfoFormRules.NameMaxLength);
        builder.Property(f => f.FatherFullName).HasMaxLength(InfoFormRules.NameMaxLength);
        builder.Property(f => f.FatherPhone).HasMaxLength(InfoFormRules.PhoneMaxLength);
        builder.Property(f => f.FatherOccupation).HasMaxLength(InfoFormRules.NameMaxLength);
        builder.Property(f => f.FamilyAddress).HasMaxLength(InfoFormRules.AddressMaxLength);
        builder.Property(f => f.DisabledOrDependentFamilyMemberDescription).HasMaxLength(InfoFormRules.DescriptionMaxLength);
        builder.Property(f => f.OtherNotes).HasMaxLength(InfoFormRules.NotesMaxLength);

        // Varsayılan decimal hassasiyeti (3,2) not ortalaması içindir; gelirler TL tutarıdır
        builder.Property(f => f.MotherMonthlyIncome).HasPrecision(12, 2);
        builder.Property(f => f.FatherMonthlyIncome).HasPrecision(12, 2);
        builder.Property(f => f.HouseholdMonthlyIncome).HasPrecision(12, 2);
        builder.Property(f => f.StudentMonthlyIncome).HasPrecision(12, 2);

        // 5.8'deki filtreler (doğum yeri, ailenin ili) için
        builder.HasIndex(f => f.BirthProvinceCode);
        builder.HasIndex(f => f.FamilyProvinceCode);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_StudentInfoForms_HouseholdSize", "[HouseholdSize] >= 1");
            t.HasCheckConstraint("CK_StudentInfoForms_DisabilityPercentage",
                "[DisabilityPercentage] IS NULL OR ([DisabilityPercentage] BETWEEN 1 AND 100)");
        });
    }
}
