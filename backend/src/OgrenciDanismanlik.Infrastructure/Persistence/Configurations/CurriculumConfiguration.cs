using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Application.Curricula;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class CurriculumConfiguration : IEntityTypeConfiguration<Curriculum>
{
    public void Configure(EntityTypeBuilder<Curriculum> builder)
    {
        builder.Property(c => c.Name).HasMaxLength(CurriculumRules.NameMaxLength);

        // Bilinçli olarak unique değil: ileride bir bölümde eski ve yeni müfredat birlikte tutulabilir
        builder.HasIndex(c => c.DepartmentId);
        builder.HasOne(c => c.Department).WithMany().HasForeignKey(c => c.DepartmentId).OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t => t.HasCheckConstraint("CK_Curricula_GraduationEcts",
            $"[GraduationEcts] BETWEEN 1 AND {CurriculumRules.MaxGraduationEcts}"));
    }
}

public class CurriculumCourseConfiguration : IEntityTypeConfiguration<CurriculumCourse>
{
    public void Configure(EntityTypeBuilder<CurriculumCourse> builder)
    {
        // Bir ders aynı müfredatta bir kez yer alır
        builder.HasIndex(c => new { c.CurriculumId, c.CourseId }).IsUnique();

        builder.HasOne(c => c.Curriculum).WithMany(c => c.Courses).HasForeignKey(c => c.CurriculumId).OnDelete(DeleteBehavior.Cascade);
        // Ders OBİS kataloğundan gelir; müfredatta kullanılıyorken silinemez
        builder.HasOne(c => c.Course).WithMany().HasForeignKey(c => c.CourseId).OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t => t.HasCheckConstraint("CK_CurriculumCourses_Semester",
            $"[Semester] BETWEEN 1 AND {CurriculumRules.MaxSemester}"));
    }
}
