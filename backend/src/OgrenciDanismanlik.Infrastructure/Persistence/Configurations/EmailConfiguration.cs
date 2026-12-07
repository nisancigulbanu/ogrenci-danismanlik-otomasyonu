using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OgrenciDanismanlik.Application.Emails;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Infrastructure.Persistence.Configurations;

public class EmailTemplateConfiguration : IEntityTypeConfiguration<EmailTemplate>
{
    public void Configure(EntityTypeBuilder<EmailTemplate> builder)
    {
        builder.Property(t => t.Name).HasMaxLength(EmailRules.TemplateNameMaxLength);
        builder.Property(t => t.Subject).HasMaxLength(EmailRules.SubjectMaxLength);
        builder.Property(t => t.Body).HasMaxLength(EmailRules.BodyMaxLength);
        builder.HasIndex(t => t.AdvisorId);
        builder.HasOne(t => t.Advisor).WithMany().HasForeignKey(t => t.AdvisorId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class EmailBatchConfiguration : IEntityTypeConfiguration<EmailBatch>
{
    public void Configure(EntityTypeBuilder<EmailBatch> builder)
    {
        builder.Property(b => b.Kind).HasConversion<string>().HasMaxLength(30);
        builder.Property(b => b.AddressChoice).HasConversion<string>().HasMaxLength(20);
        builder.Property(b => b.TemplateKey).HasMaxLength(50);
        // Hatırlatmada konu kategori adını içerir; elle yazılan konu en fazla 150 karakter
        builder.Property(b => b.Subject).HasMaxLength(300);
        builder.Property(b => b.Body).HasMaxLength(EmailRules.BodyMaxLength + 500);

        // Danışmanın gönderim listesi
        builder.HasIndex(b => new { b.AdvisorId, b.CreatedAt });
        // Kategoriye ikinci hatırlatma gitmesin diye aranır
        builder.HasIndex(b => b.DocumentCategoryId);

        builder.HasOne(b => b.Advisor).WithMany().HasForeignKey(b => b.AdvisorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(b => b.DocumentCategory).WithMany().HasForeignKey(b => b.DocumentCategoryId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class EmailMessageConfiguration : IEntityTypeConfiguration<EmailMessage>
{
    public void Configure(EntityTypeBuilder<EmailMessage> builder)
    {
        builder.Property(m => m.ToAddress).HasMaxLength(EmailRules.AddressMaxLength);
        builder.Property(m => m.Subject).HasMaxLength(300);
        // Doldurulmuş metin + alt bilgi satırı
        builder.Property(m => m.Body).HasMaxLength(EmailRules.BodyMaxLength + 1500);
        builder.Property(m => m.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(m => m.AddressSource).HasConversion<string>().HasMaxLength(20);
        builder.Property(m => m.LastError).HasMaxLength(EmailRules.ErrorMaxLength);

        // Kuyruk: zamanı gelmiş bekleyen mailler
        builder.HasIndex(m => new { m.Status, m.NextAttemptAt });
        // Öğrenci detayındaki mailler
        builder.HasIndex(m => m.StudentId);

        builder.HasOne(m => m.Batch).WithMany(b => b.Messages).HasForeignKey(m => m.EmailBatchId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(m => m.Student).WithMany().HasForeignKey(m => m.StudentId).OnDelete(DeleteBehavior.Restrict);
    }
}
