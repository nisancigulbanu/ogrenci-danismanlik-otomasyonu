using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Application.Documents;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> builder)
    {
        builder.Property(d => d.Description).HasMaxLength(DocumentRules.DescriptionMaxLength);
        builder.Property(d => d.OriginalFileName).HasMaxLength(DocumentRules.FileNameMaxLength);
        builder.Property(d => d.StoredFileName).HasMaxLength(36);
        builder.Property(d => d.ContentType).HasMaxLength(50);
        builder.Property(d => d.ReviewNote).HasMaxLength(DocumentRules.ReviewNoteMaxLength);
        builder.Property(d => d.RowVersion).IsRowVersion();

        builder.HasIndex(d => d.StoredFileName).IsUnique();

        // Bir belgenin en fazla bir düzeltilmiş sürümü olur
        builder.HasIndex(d => d.ReplacesDocumentId)
            .IsUnique()
            .HasFilter("[ReplacesDocumentId] IS NOT NULL")
            .HasDatabaseName("UX_Documents_Replaces");

        // Öğrencinin listesi ve danışmanın "incelenecek belgeler" listesi için
        builder.HasIndex(d => new { d.StudentId, d.UploadedAt });
        builder.HasIndex(d => new { d.Status, d.UploadedAt });

        builder.HasOne(d => d.Student).WithMany().HasForeignKey(d => d.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(d => d.ReplacesDocument).WithMany().HasForeignKey(d => d.ReplacesDocumentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(d => d.DocumentCategory).WithMany().HasForeignKey(d => d.DocumentCategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(d => d.ReviewedByAdvisor).WithMany().HasForeignKey(d => d.ReviewedByAdvisorId).OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Documents_Size", "[SizeBytes] > 0");
            // Kategoriye yüklenen belgenin kategorisi vardır; diğer türlerde kategori olmaz (8.6)
            t.HasCheckConstraint("CK_Documents_Category",
                "([Type] = 'Category' AND [DocumentCategoryId] IS NOT NULL) OR ([Type] <> 'Category' AND [DocumentCategoryId] IS NULL)");
            t.HasCheckConstraint("CK_Documents_Review", "([Status] = 'Pending' AND [ReviewedAt] IS NULL) OR ([Status] <> 'Pending' AND [ReviewedAt] IS NOT NULL)");
        });
    }
}
