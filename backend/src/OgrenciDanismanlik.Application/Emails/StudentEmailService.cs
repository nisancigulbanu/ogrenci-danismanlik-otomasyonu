using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Emails;

/// <summary>Öğrencinin danışmana yazdığı mail (8.8).</summary>
public sealed record AdvisorEmailRequest(string Subject, string Body);

/// <summary>Öğrencinin danışmana gönderdiği mail ve durumu (öğrencinin kendi listesi).</summary>
public sealed record SentToAdvisorItem(int Id, string Subject, string Body, string AdvisorName, EmailStatus Status,
    DateTime CreatedAt, DateTime? SentAt);

/// <summary>"Danışmanıma mail" ekranı: açık mı, danışman, sınırlar ve son gönderilenler.</summary>
public sealed record MyAdvisorEmails(bool Enabled, string? AdvisorName, int DailyLimit, int SentLast24Hours,
    int SubjectMaxLength, int BodyMaxLength, IReadOnlyList<SentToAdvisorItem> Items);

public interface IStudentEmailService
{
    Task<ServiceResult<MyAdvisorEmails>> GetMineAsync(CancellationToken cancellationToken = default);

    /// <summary>Maili aktif danışmanın kurumsal adresine kuyruğa yazar (arka planda gider) ve işlem kaydına yazar.</summary>
    Task<ServiceResult<SentToAdvisorItem>> SendAsync(AdvisorEmailRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// Öğrencinin aktif danışmanına mail göndermesi (8.8). Kurallar:
/// - Yalnızca öğrenci gönderir, yalnızca kendi AKTİF danışmanına; alıcıyı öğrenci seçemez (sunucu bulur).
/// - Danışmanın OBİS'teki kurumsal adresine gider; "Yanıtla" öğrencinin okul adresine gider.
/// - Son 24 saatte en fazla <see cref="EmailRules.StudentDailyLimit"/> mail (kötüye kullanıma karşı).
/// - Danışmanın mailiyle aynı kuyruk ve tablolar kullanılır (tür StudentToAdvisor); danışman ve bölüm başkanı öğrenci
///   detayındaki mail listesinde görür. İşlem kaydına konu ve metin yazılmaz.
/// </summary>
public class StudentEmailService(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IAuditLogger audit,
    IAppClock clock,
    IOptions<EmailOptions> options) : IStudentEmailService
{
    private const int ListSize = 20;

    public async Task<ServiceResult<MyAdvisorEmails>> GetMineAsync(CancellationToken cancellationToken = default)
    {
        if (!IsStudent(out var studentId))
        {
            return Forbidden<MyAdvisorEmails>();
        }
        var advisor = await ActiveAdvisorAsync(studentId, cancellationToken);
        var mine = Mine(studentId);
        var items = await mine
            .OrderByDescending(m => m.Batch.CreatedAt).ThenByDescending(m => m.Id)
            .Take(ListSize)
            .Select(m => new SentToAdvisorItem(m.Id, m.Subject, m.Body,
                m.Batch.Advisor.Title + " " + m.Batch.Advisor.FirstName + " " + m.Batch.Advisor.LastName,
                m.Status, m.Batch.CreatedAt, m.SentAt))
            .ToListAsync(cancellationToken);
        return ServiceResult<MyAdvisorEmails>.Ok(new MyAdvisorEmails(
            options.Value.Enabled, advisor?.Name, EmailRules.StudentDailyLimit, await SentLast24HoursAsync(studentId, cancellationToken),
            EmailRules.SubjectMaxLength, EmailRules.BodyMaxLength, items));
    }

    public async Task<ServiceResult<SentToAdvisorItem>> SendAsync(AdvisorEmailRequest request, CancellationToken cancellationToken = default)
    {
        if (!IsStudent(out var studentId))
        {
            return Forbidden<SentToAdvisorItem>();
        }
        if (!options.Value.Enabled)
        {
            return Fail<SentToAdvisorItem>(ServiceError.Conflict,
                "Mail gönderimi şu anda kapalı; sistem yöneticisinin mail sunucusu ayarlarını yapması gerekiyor.");
        }
        if (EmailRules.ValidateStudentMessage(request.Subject, request.Body) is { } error)
        {
            return Fail<SentToAdvisorItem>(ServiceError.Validation, error);
        }
        var advisor = await ActiveAdvisorAsync(studentId, cancellationToken);
        if (advisor is null)
        {
            return Fail<SentToAdvisorItem>(ServiceError.Conflict, "Atanmış bir danışmanınız olmadığı için mail gönderemezsiniz.");
        }
        if (await SentLast24HoursAsync(studentId, cancellationToken) >= EmailRules.StudentDailyLimit)
        {
            return Fail<SentToAdvisorItem>(ServiceError.Conflict,
                $"Danışmanınıza 24 saat içinde en fazla {EmailRules.StudentDailyLimit} mail gönderebilirsiniz. Daha sonra yeniden deneyin.");
        }

        var student = await db.Students.AsNoTracking().Where(s => s.Id == studentId)
            .Select(s => new { s.FirstName, s.LastName, s.StudentNumber, s.Email })
            .SingleAsync(cancellationToken);
        var now = clock.UtcNow;
        var subject = request.Subject.Trim();
        var body = EmailRules.NormalizeBody(request.Body);
        var message = new EmailMessage
        {
            StudentId = studentId,
            ToAddress = advisor.Email,
            AddressSource = EmailAddressSource.School,
            Subject = subject,
            Body = body + EmailRules.StudentFooter($"{student.FirstName} {student.LastName}", student.StudentNumber, student.Email),
            Status = EmailStatus.Pending,
            NextAttemptAt = now
        };
        var batch = new EmailBatch
        {
            Kind = EmailKind.StudentToAdvisor,
            AdvisorId = advisor.Id,
            Subject = subject,
            Body = body,
            AddressChoice = EmailAddressChoice.School,
            CreatedAt = now,
            Messages = [message]
        };
        db.EmailBatches.Add(batch);
        await db.SaveChangesAsync(cancellationToken);

        // KVKK: kimin kime mail gönderdiği kayda geçer; konu ve metin yazılmaz
        await audit.LogAsync(AuditActions.EmailSent, currentUser.UserId, nameof(EmailBatch), batch.Id.ToString(),
            details: $"öğrenciden danışmana, 1 mail; danışman={advisor.Id}", cancellationToken: cancellationToken);

        return ServiceResult<SentToAdvisorItem>.Ok(new SentToAdvisorItem(message.Id, message.Subject, message.Body, advisor.Name,
            message.Status, batch.CreatedAt, null));
    }

    // --- Yardımcılar ---

    private sealed record ActiveAdvisor(int Id, string Name, string Email);

    private Task<ActiveAdvisor?> ActiveAdvisorAsync(int studentId, CancellationToken cancellationToken) =>
        db.AdvisorAssignments.AsNoTracking()
            .Where(a => a.StudentId == studentId && a.EndDate == null)
            .Select(a => new ActiveAdvisor(a.AdvisorId, a.Advisor.Title + " " + a.Advisor.FirstName + " " + a.Advisor.LastName, a.Advisor.Email))
            .SingleOrDefaultAsync(cancellationToken);

    /// <summary>Öğrencinin danışmana yazdığı mailler (eski danışmanlarına yazdıkları dahil).</summary>
    private IQueryable<EmailMessage> Mine(int studentId) =>
        db.EmailMessages.AsNoTracking().Where(m => m.StudentId == studentId && m.Batch.Kind == EmailKind.StudentToAdvisor);

    private Task<int> SentLast24HoursAsync(int studentId, CancellationToken cancellationToken)
    {
        var since = clock.UtcNow.AddHours(-24);
        return Mine(studentId).CountAsync(m => m.Batch.CreatedAt > since, cancellationToken);
    }

    private bool IsStudent(out int studentId)
    {
        studentId = currentUser.StudentId ?? 0;
        return currentUser.IsInRole(Roles.Student) && currentUser.StudentId is not null;
    }

    private static ServiceResult<T> Forbidden<T>() => Fail<T>(ServiceError.Forbidden, "Danışmana mail yalnızca öğrenciler gönderebilir.");

    private static ServiceResult<T> Fail<T>(ServiceError error, string message) => ServiceResult<T>.Fail(error, message);
}
