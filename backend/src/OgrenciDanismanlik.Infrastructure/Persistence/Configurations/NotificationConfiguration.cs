using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Application.Notifications;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.Property(n => n.Type).HasConversion<string>().HasMaxLength(40);
        builder.Property(n => n.Title).HasMaxLength(NotificationRules.TitleMaxLength);
        builder.Property(n => n.Body).HasMaxLength(NotificationRules.BodyMaxLength);
        builder.Property(n => n.Link).HasMaxLength(200);
        builder.Property(n => n.GroupKey).HasMaxLength(100);
        builder.Property(n => n.RecipientRole).HasMaxLength(32);
        builder.Property(n => n.Payload).HasMaxLength(NotificationRules.PayloadMaxLength);

        // Liste ve okunmamış sayısı için
        builder.HasIndex(n => new { n.RecipientStudentId, n.ReadAt, n.CreatedAt });
        builder.HasIndex(n => new { n.RecipientAdvisorId, n.ReadAt, n.CreatedAt });
        builder.HasIndex(n => new { n.RecipientRole, n.ReadAt, n.CreatedAt });

        // Bir danışmanın aynı gruptaki (ör. günün uyarı özeti) okunmamış tek bildirimi olur
        builder.HasIndex(n => new { n.RecipientAdvisorId, n.GroupKey })
            .IsUnique()
            .HasFilter("[GroupKey] IS NOT NULL AND [ReadAt] IS NULL")
            .HasDatabaseName("UX_Notifications_OpenGroup");

        // Rol kutusunda da (ör. senkronizasyon hatası) gruptaki okunmamış tek bildirim
        builder.HasIndex(n => new { n.RecipientRole, n.GroupKey })
            .IsUnique()
            .HasFilter("[RecipientRole] IS NOT NULL AND [GroupKey] IS NOT NULL AND [ReadAt] IS NULL")
            .HasDatabaseName("UX_Notifications_OpenRoleGroup");

        builder.HasOne(n => n.RecipientStudent).WithMany().HasForeignKey(n => n.RecipientStudentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(n => n.RecipientAdvisor).WithMany().HasForeignKey(n => n.RecipientAdvisorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(n => n.RelatedStudent).WithMany().HasForeignKey(n => n.RelatedStudentId).OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t => t.HasCheckConstraint("CK_Notifications_OneRecipient",
            "(CASE WHEN [RecipientStudentId] IS NULL THEN 0 ELSE 1 END"
            + " + CASE WHEN [RecipientAdvisorId] IS NULL THEN 0 ELSE 1 END"
            + " + CASE WHEN [RecipientRole] IS NULL THEN 0 ELSE 1 END) = 1"));
    }
}
