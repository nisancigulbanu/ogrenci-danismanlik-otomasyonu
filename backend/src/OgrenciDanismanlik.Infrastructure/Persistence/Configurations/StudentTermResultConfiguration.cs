using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class StudentTermResultConfiguration : IEntityTypeConfiguration<StudentTermResult>
{
    public void Configure(EntityTypeBuilder<StudentTermResult> builder)
    {
        // Bir öğrencinin bir dönem için tek ortalaması olur
        builder.HasIndex(r => new { r.StudentId, r.TermId }).IsUnique();

        builder.HasOne(r => r.Student)
            .WithMany(s => s.TermResults)
            .HasForeignKey(r => r.StudentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(r => r.Term)
            .WithMany()
            .HasForeignKey(r => r.TermId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t => t.HasCheckConstraint("CK_StudentTermResults_TermGpa", "[TermGpa] >= 0 AND [TermGpa] <= 4"));
    }
}
