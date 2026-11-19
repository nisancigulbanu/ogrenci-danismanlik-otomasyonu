using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class StudentConfiguration : IEntityTypeConfiguration<Student>
{
    public void Configure(EntityTypeBuilder<Student> builder)
    {
        builder.Property(s => s.StudentNumber).HasMaxLength(20);
        builder.Property(s => s.FirstName).HasMaxLength(100);
        builder.Property(s => s.LastName).HasMaxLength(100);
        builder.Property(s => s.Email).HasMaxLength(150);

        builder.HasIndex(s => s.StudentNumber).IsUnique();
        // Ad/soyad ile arama ve listeleme için
        builder.HasIndex(s => new { s.LastName, s.FirstName });

        builder.HasOne(s => s.Department)
            .WithMany(d => d.Students)
            .HasForeignKey(s => s.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);

        // OBİS'teki danışman (senkronizasyon yazar); danışmanın kendi Assignments listesiyle karışmasın diye ters yön yok
        builder.HasOne(s => s.ObisAdvisor)
            .WithMany()
            .HasForeignKey(s => s.ObisAdvisorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Students_Gpa", "[Gpa] IS NULL OR ([Gpa] >= 0 AND [Gpa] <= 4)");
            t.HasCheckConstraint("CK_Students_ClassYear", "[ClassYear] BETWEEN 1 AND 7");
        });
    }
}
