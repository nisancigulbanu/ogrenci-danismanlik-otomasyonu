using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Application.MeetingNotes;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class MeetingNoteConfiguration : IEntityTypeConfiguration<MeetingNote>
{
    public void Configure(EntityTypeBuilder<MeetingNote> builder)
    {
        builder.Property(n => n.Summary).HasMaxLength(MeetingNoteRules.SummaryMaxLength);
        builder.Property(n => n.Decision).HasMaxLength(MeetingNoteRules.DecisionMaxLength);
        builder.Property(n => n.NextStep).HasMaxLength(MeetingNoteRules.NextStepMaxLength);

        // Yazarın kopyası; uzunluklar Advisors tablosuyla uyumlu (Title 50, Ad + " " + Soyad en fazla 201)
        builder.Property(n => n.AuthorTitle).HasMaxLength(50);
        builder.Property(n => n.AuthorFullName).HasMaxLength(201);

        // Zaman çizelgesi ve öğrenci listesindeki "son görüşme" sorgusu için
        builder.HasIndex(n => new { n.StudentId, n.MeetingDate }).IsDescending(false, true);

        // Danışman panelindeki (2.5) "takip gerektiren görüşmeler" için
        builder.HasIndex(n => new { n.AdvisorId, n.RequiresFollowUp });

        // OBİS kayıtları silinmez (pasife alınır); yine de not varken öğrenci/danışman silinemesin
        builder.HasOne(n => n.Student)
            .WithMany()
            .HasForeignKey(n => n.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(n => n.Advisor)
            .WithMany()
            .HasForeignKey(n => n.AdvisorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t => t.HasCheckConstraint("CK_MeetingNotes_NextMeetingDate",
            "[NextMeetingDate] IS NULL OR ([RequiresFollowUp] = 1 AND [NextMeetingDate] > [MeetingDate])"));
    }
}
