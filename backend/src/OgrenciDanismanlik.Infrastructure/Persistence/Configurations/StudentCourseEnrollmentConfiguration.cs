using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class StudentCourseEnrollmentConfiguration : IEntityTypeConfiguration<StudentCourseEnrollment>
{
    public void Configure(EntityTypeBuilder<StudentCourseEnrollment> builder)
    {
        builder.Property(e => e.LetterGrade).HasMaxLength(2);

        // Aynı ders aynı dönemde bir kez alınır
        builder.HasIndex(e => new { e.StudentId, e.CourseId, e.TermId }).IsUnique();

        builder.HasOne(e => e.Student)
            .WithMany(s => s.Enrollments)
            .HasForeignKey(e => e.StudentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.Course)
            .WithMany()
            .HasForeignKey(e => e.CourseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Term)
            .WithMany()
            .HasForeignKey(e => e.TermId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Enrollments_AttemptNumber", "[AttemptNumber] >= 1");
            t.HasCheckConstraint("CK_Enrollments_Absence", "[AbsenceCount] IS NULL OR [AbsenceCount] >= 0");
        });
    }
}
