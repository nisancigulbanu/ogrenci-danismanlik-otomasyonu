using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Notifications;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Emails;

public interface IEmailDispatcher
{
    /// <summary>Zamanı gelmiş "Bekliyor" maillerden en çok <paramref name="max"/> tanesini gönderir; gönderilen sayıyı döndürür.</summary>
    Task<int> DispatchPendingAsync(int max, CancellationToken cancellationToken = default);

    /// <summary>Son günü yaklaşan belge kategorileri için yüklemeyenlere hatırlatma maillerini kuyruğa yazar; mail sayısını döndürür.</summary>
    Task<int> QueueDueRemindersAsync(CancellationToken cancellationToken = default);

    /// <summary>Saklama süresini aşmış gönderilmiş / gönderilemedi mailleri siler; silinen mail sayısını döndürür.</summary>
    Task<int> DeleteExpiredAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Mail kuyruğu ve otomatik hatırlatmalar (8.7). Arka plan görevi çağırır (kullanıcı yoktur; yetki burada değil, kuyruğa
/// yazılırken denetlenmiştir). Başarısız mail 5 ve 30 dakika sonra yeniden denenir, üçüncü hatada "Gönderilemedi" olur.
/// </summary>
public class EmailDispatcher(
    IApplicationDbContext db,
    IEmailSender sender,
    IAppClock clock,
    IOptions<EmailOptions> options,
    ILogger<EmailDispatcher> logger) : IEmailDispatcher
{
    public async Task<int> DispatchPendingAsync(int max, CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var due = await db.EmailMessages
            .Where(m => m.Status == EmailStatus.Pending && m.NextAttemptAt <= now)
            .OrderBy(m => m.NextAttemptAt).ThenBy(m => m.Id)
            .Take(Math.Max(1, max))
            .Include(m => m.Batch).ThenInclude(b => b.Advisor)
            .Include(m => m.Student)
            .ToListAsync(cancellationToken);

        var sent = 0;
        foreach (var message in due)
        {
            var envelope = EmailRules.ApplyTestRedirect(Envelope(message), message.AddressSource, options.Value.TestRedirectTo);
            message.Attempts++;
            try
            {
                await sender.SendAsync(envelope, cancellationToken);
                message.Status = EmailStatus.Sent;
                message.SentAt = clock.UtcNow;
                message.LastError = null;
                sent++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                message.LastError = EmailRules.ShortError(ex);
                if (EmailRules.RetryDelay(message.Attempts) is { } delay)
                {
                    message.NextAttemptAt = clock.UtcNow + delay;
                }
                else
                {
                    message.Status = EmailStatus.Failed;
                }
                // Alıcı adresi kişisel veridir; günlüğe yalnızca mail Id'si yazılır
                logger.LogWarning("Mail {MessageId} gönderilemedi ({Attempt}. deneme): {Error}", message.Id, message.Attempts, message.LastError);
            }
            // Her mailden sonra kaydedilir: süreç yarıda kesilirse gönderilmiş mail yeniden gönderilmez
            await db.SaveChangesAsync(cancellationToken);
        }
        return sent;
    }

    public async Task<int> QueueDueRemindersAsync(CancellationToken cancellationToken = default)
    {
        var today = clock.Today;
        var daysBefore = Math.Max(0, options.Value.ReminderDaysBefore);
        var lastDay = today.AddDays(daysBefore);
        var categories = await db.DocumentCategories.AsNoTracking()
            .Where(c => c.ClosedAt == null && c.ClosesOn >= today && c.ClosesOn <= lastDay && c.OpensOn < today)
            .Where(c => !db.EmailBatches.Any(b => b.DocumentCategoryId == c.Id && b.Kind == EmailKind.DeadlineReminder))
            .Select(c => new
            {
                c.Id, c.Name, c.OpensOn, c.ClosesOn, c.ClosedAt, c.AdvisorId,
                AdvisorName = c.Advisor.Title + " " + c.Advisor.FirstName + " " + c.Advisor.LastName,
                // Yüklemeyen, hâlâ bu danışmanın aktif öğrencisi olan seçilmiş öğrenciler
                Students = c.Students
                    .Where(s => s.Student.IsActive
                        && db.AdvisorAssignments.Any(a => a.StudentId == s.StudentId && a.AdvisorId == c.AdvisorId && a.EndDate == null)
                        && !db.Documents.Any(d => d.DocumentCategoryId == c.Id && d.StudentId == s.StudentId))
                    .Select(s => new { s.StudentId, s.Student.FirstName, s.Student.LastName, s.Student.StudentNumber, s.Student.Email,
                        DepartmentName = s.Student.Department.Name })
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        var queued = 0;
        var now = clock.UtcNow;
        foreach (var c in categories)
        {
            if (!EmailRules.IsReminderDue(c.OpensOn, c.ClosesOn, c.ClosedAt, today, daysBefore) || c.Students.Count == 0)
            {
                continue;
            }
            var subject = $"Hatırlatma: \"{c.Name}\" için son gün {NotificationTexts.Day(c.ClosesOn)}";
            var batch = new EmailBatch
            {
                Kind = EmailKind.DeadlineReminder,
                AdvisorId = c.AdvisorId,
                Subject = subject,
                Body = ReminderBody("{ad}", c.Name, c.ClosesOn, "{danisman}"),
                AddressChoice = EmailAddressChoice.School,
                DocumentCategoryId = c.Id,
                CreatedAt = now
            };
            foreach (var s in c.Students)
            {
                batch.Messages.Add(new EmailMessage
                {
                    StudentId = s.StudentId,
                    ToAddress = s.Email,
                    Subject = subject,
                    // Kategori adı alan olarak yorumlanmasın diye metin doğrudan kurulur (Render kullanılmaz)
                    Body = ReminderBody(s.FirstName, c.Name, c.ClosesOn, c.AdvisorName) + EmailRules.ReminderFooter(c.AdvisorName),
                    Status = EmailStatus.Pending,
                    NextAttemptAt = now
                });
            }
            db.EmailBatches.Add(batch);
            queued += batch.Messages.Count;
        }
        if (queued > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        return queued;
    }

    public async Task<int> DeleteExpiredAsync(CancellationToken cancellationToken = default)
    {
        var cutoff = clock.UtcNow.AddDays(-Math.Max(1, options.Value.RetentionDays));
        var deleted = await db.EmailMessages
            .Where(m => m.Status != EmailStatus.Pending && m.Batch.CreatedAt < cutoff)
            .ExecuteDeleteAsync(cancellationToken);
        await db.EmailBatches
            .Where(b => b.CreatedAt < cutoff && !b.Messages.Any())
            .ExecuteDeleteAsync(cancellationToken);
        return deleted;
    }

    /// <summary>
    /// "Yanıtla" karşı tarafa gider: danışmanın mailinde danışmanın kurumsal adresine, öğrencinin danışmana yazdığı mailde
    /// öğrencinin okul adresine (8.8).
    /// </summary>
    private static EmailEnvelope Envelope(EmailMessage message)
    {
        if (message.Batch.Kind == EmailKind.StudentToAdvisor)
        {
            var student = message.Student;
            return new EmailEnvelope(message.ToAddress, student.Email, $"{student.FirstName} {student.LastName}", message.Subject, message.Body);
        }
        var advisor = message.Batch.Advisor;
        return new EmailEnvelope(message.ToAddress, advisor.Email, $"{advisor.Title} {advisor.FirstName} {advisor.LastName}",
            message.Subject, message.Body);
    }

    private static string ReminderBody(string firstName, string categoryName, DateOnly closesOn, string advisorName) =>
        $"Merhaba {firstName},\n\nDanışmanınız {advisorName} sizden \"{categoryName}\" belgesini istedi; henüz yüklemediniz. "
        + $"Son gün: {NotificationTexts.Day(closesOn)}.\n\nBelgeyi Öğrenci Danışmanlık Sistemi'nde \"Belgelerim\" sayfasından yükleyebilirsiniz.";
}
