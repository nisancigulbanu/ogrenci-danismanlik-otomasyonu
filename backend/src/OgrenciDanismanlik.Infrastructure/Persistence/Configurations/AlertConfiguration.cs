using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class AlertConfiguration : IEntityTypeConfiguration<Alert>
{
    public void Configure(EntityTypeBuilder<Alert> builder)
    {
        // Aynı koşul için tek kayıt (öğrenci, tür, dönem); koşul kalkıp geri dönerse kayıt yeniden açılır
        builder.HasIndex(a => new { a.StudentId, a.Type, a.TermId })
            .IsUnique()
            .HasDatabaseName("UX_Alerts_Key");

        // Öğrenci listesindeki "Dikkat" durumu ve detay kartı için
        builder.HasIndex(a => new { a.StudentId, a.ResolvedAt });

        builder.HasOne(a => a.Student).WithMany().HasForeignKey(a => a.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.Term).WithMany().HasForeignKey(a => a.TermId).OnDelete(DeleteBehavior.Restrict);

        // Not silinirse bağlantı kalkar; servis ayrıca uyarıyı "açık"a döndürür
        builder.HasOne(a => a.DiscussedInMeetingNote)
            .WithMany()
            .HasForeignKey(a => a.DiscussedInMeetingNoteId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
