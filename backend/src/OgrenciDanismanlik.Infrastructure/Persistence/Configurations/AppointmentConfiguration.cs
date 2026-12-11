using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class AppointmentConfiguration : IEntityTypeConfiguration<Appointment>
{
    /// <summary>Dilimi tutan durumlar; AppointmentRules.SlotHoldingStatuses ile aynı olmalı.</summary>
    public const string SlotHoldingFilter = "[Status] IN ('Pending','Proposed','Approved')";

    public void Configure(EntityTypeBuilder<Appointment> builder)
    {
        builder.Property(a => a.Description).HasMaxLength(AppointmentRules.DescriptionMaxLength);
        builder.Property(a => a.TopicTitle).HasMaxLength(AppointmentRules.TopicTitleMaxLength);
        builder.Property(a => a.ResponseNote).HasMaxLength(AppointmentRules.ResponseNoteMaxLength);
        builder.Property(a => a.CancelledByRole).HasMaxLength(20);
        builder.Property(a => a.RowVersion).IsRowVersion();

        // Çakışma kuralının veritabanı garantisi: bir danışmanın aynı başlangıç saatinde dilimi tutan tek randevusu olur.
        // Saatler sabit dilim ızgarasında olduğu için "çakışma" = "aynı başlangıç". Uygulamadaki kontrol yarışta
        // atlansa bile (iki öğrenci aynı anda) ikinci kayıt reddedilir.
        builder.HasIndex(a => new { a.AdvisorId, a.Date, a.StartTime })
            .IsUnique()
            .HasFilter(SlotHoldingFilter)
            .HasDatabaseName("UX_Appointments_AdvisorSlot");

        // Öğrencinin açık talep sayısı ve "Taleplerim" listesi için
        builder.HasIndex(a => new { a.StudentId, a.Status });

        // Danışmanın bekleyen / yaklaşan listeleri ve panel için
        builder.HasIndex(a => new { a.AdvisorId, a.Status, a.Date });

        builder.HasOne(a => a.Student)
            .WithMany()
            .HasForeignKey(a => a.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(a => a.Advisor)
            .WithMany()
            .HasForeignKey(a => a.AdvisorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Appointments_Times", "[EndTime] > [StartTime]");
            // Başlık yalnızca "Diğer" konusunda tutulur (8.1). 8.1'den önceki "Diğer" kayıtlarında boş olabildiği için
            // zorunluluk veritabanında değil, uygulamada denetlenir.
            t.HasCheckConstraint("CK_Appointments_TopicTitle", "[TopicTitle] IS NULL OR [Topic] = 'Other'");
        });
    }
}
