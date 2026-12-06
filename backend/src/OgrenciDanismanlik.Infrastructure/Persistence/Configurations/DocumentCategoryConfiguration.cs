using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Application.Documents;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class DocumentCategoryConfiguration : IEntityTypeConfiguration<DocumentCategory>
{
    public void Configure(EntityTypeBuilder<DocumentCategory> builder)
    {
        builder.Property(c => c.Name).HasMaxLength(DocumentCategoryRules.NameMaxLength);
        builder.Property(c => c.Description).HasMaxLength(DocumentCategoryRules.DescriptionMaxLength);

        // Danışmanın kategori listesi
        builder.HasIndex(c => new { c.AdvisorId, c.ClosesOn });

        builder.HasOne(c => c.Advisor).WithMany().HasForeignKey(c => c.AdvisorId).OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t => t.HasCheckConstraint("CK_DocumentCategories_Dates", "[ClosesOn] >= [OpensOn]"));
    }
}

public class DocumentCategoryStudentConfiguration : IEntityTypeConfiguration<DocumentCategoryStudent>
{
    public void Configure(EntityTypeBuilder<DocumentCategoryStudent> builder)
    {
        builder.HasKey(s => new { s.DocumentCategoryId, s.StudentId });
        // Öğrencinin açık kategorileri için
        builder.HasIndex(s => s.StudentId);

        builder.HasOne(s => s.DocumentCategory).WithMany(c => c.Students)
            .HasForeignKey(s => s.DocumentCategoryId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(s => s.Student).WithMany().HasForeignKey(s => s.StudentId).OnDelete(DeleteBehavior.Restrict);
    }
}
