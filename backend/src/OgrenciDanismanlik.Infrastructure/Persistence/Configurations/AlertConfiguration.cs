using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class AlertConfiguration : IEntityTypeConfiguration<Alert>
{
    public void Configure(EntityTypeBuilder<Alert> builder)
    {
        // Aynı koşul için tek kayıt; koşul kalkıp geri dönerse kayıt yeniden açılır.
        // EF, boş olabilen sütunlu unique index'e varsayılan olarak "[CourseId] IS NOT NULL" filtresi ekler; bu durumda
        // GANO uyarıları (CourseId boş) korunmazdı. Filtre kaldırılır: SQL Server'da NULL'lar eşit sayılır, tek kayıt kalır.
        builder.HasIndex(a => new { a.StudentId, a.Type, a.TermId, a.CourseId })
            .IsUnique()
            .HasFilter(null)
            .HasDatabaseName("UX_Alerts_Key");

        // Öğrenci listesindeki "Dikkat" durumu ve detay kartı için
        builder.HasIndex(a => new { a.StudentId, a.ResolvedAt });

        builder.HasOne(a => a.Student).WithMany().HasForeignKey(a => a.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.Term).WithMany().HasForeignKey(a => a.TermId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.Course).WithMany().HasForeignKey(a => a.CourseId).OnDelete(DeleteBehavior.Restrict);

        // Not silinirse bağlantı kalkar; servis ayrıca uyarıyı "açık"a döndürür
        builder.HasOne(a => a.DiscussedInMeetingNote)
            .WithMany()
            .HasForeignKey(a => a.DiscussedInMeetingNoteId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
