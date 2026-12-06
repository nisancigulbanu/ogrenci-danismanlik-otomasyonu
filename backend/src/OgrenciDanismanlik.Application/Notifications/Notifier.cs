using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Notifications;

/// <summary>Danışman ataması değişen öğrenci (önceki danışman yoksa ilk atamadır).</summary>
public sealed record AdvisorChange(int StudentId, int? PreviousAdvisorId, int NewAdvisorId);

/// <summary>
/// Bildirim üretimi. Bildirimler DbContext'e izlenen kayıt olarak eklenir ama KAYDEDİLMEZ: çağıran servisin
/// SaveChanges'ı (ve varsa transaction'ı) içinde kalıcı olurlar. İşlem başarısız olursa bildirim de oluşmaz.
/// </summary>
public interface INotifier
{
    Task AppointmentRequestedAsync(Appointment appointment, CancellationToken cancellationToken = default);

    /// <summary>Randevu durum değişikliği; tamamlandı / gelmedi bildirim üretmez.</summary>
    Task AppointmentChangedAsync(Appointment appointment, AppointmentAction action, AppointmentActor actor,
        CancellationToken cancellationToken = default);

    Task DocumentUploadedAsync(Document document, CancellationToken cancellationToken = default);
    Task DocumentReviewedAsync(Document document, CancellationToken cancellationToken = default);

    /// <summary>Danışman kategori açtı ya da kategoriye öğrenci ekledi (8.6): eklenen öğrencilere "belge istiyor".</summary>
    Task DocumentRequestedAsync(DocumentCategory category, IReadOnlyCollection<int> studentIds, CancellationToken cancellationToken = default);

    /// <summary>Öğrenciye "danışmanınız değişti", yeni danışmana gün içi "yeni öğrenci atandı" özeti.</summary>
    Task AdvisorsChangedAsync(IReadOnlyCollection<AdvisorChange> changes, IReadOnlyDictionary<int, int> cancelledAppointmentsByStudent,
        CancellationToken cancellationToken = default);

    /// <summary>Değerlendirmede açılan / yeniden açılan uyarılar; aktif danışman başına gün içi özet.</summary>
    Task AlertsOpenedAsync(IReadOnlyCollection<(int StudentId, AlertType Type)> alerts, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sistem yöneticisi rol kutusuna "senkronizasyon başarısız". Okunmamış hata bildirimi varsa yenisi açılmaz,
    /// ardışık hata sayısıyla güncellenir; okunduysa yenisi açılır.
    /// </summary>
    Task SyncFailedAsync(DateTime startedAtUtc, CancellationToken cancellationToken = default);
}

public class Notifier(IApplicationDbContext db, IAppClock clock) : INotifier
{
    public async Task AppointmentRequestedAsync(Appointment appointment, CancellationToken cancellationToken = default)
    {
        var studentName = await StudentNameAsync(appointment.StudentId, cancellationToken);
        AddForAdvisor(appointment.AdvisorId, appointment.StudentId,
            NotificationTexts.AppointmentRequested(studentName, appointment.Date, appointment.StartTime, appointment.Topic));
    }

    public async Task AppointmentChangedAsync(
        Appointment appointment, AppointmentAction action, AppointmentActor actor, CancellationToken cancellationToken = default)
    {
        var (date, time) = (appointment.Date, appointment.StartTime);
        switch (action, actor)
        {
            case (AppointmentAction.Approve, _):
                AddForStudent(appointment.StudentId,
                    NotificationTexts.AppointmentApproved(date, time, await AdvisorNameAsync(appointment.AdvisorId, cancellationToken)));
                break;
            case (AppointmentAction.Reject, _):
                AddForStudent(appointment.StudentId, NotificationTexts.AppointmentRejected(date, time));
                break;
            case (AppointmentAction.Propose, _):
                AddForStudent(appointment.StudentId, NotificationTexts.AppointmentProposed(date, time));
                break;
            case (AppointmentAction.Accept, _):
                AddForAdvisor(appointment.AdvisorId, appointment.StudentId,
                    NotificationTexts.AppointmentProposalAccepted(await StudentNameAsync(appointment.StudentId, cancellationToken), date, time));
                break;
            case (AppointmentAction.Cancel, AppointmentActor.Student):
                AddForAdvisor(appointment.AdvisorId, appointment.StudentId,
                    NotificationTexts.AppointmentCancelledByStudent(await StudentNameAsync(appointment.StudentId, cancellationToken), date, time));
                break;
            case (AppointmentAction.Cancel, AppointmentActor.Advisor):
                AddForStudent(appointment.StudentId, NotificationTexts.AppointmentCancelledByAdvisor(date, time));
                break;
            // Tamamlandı / gelmedi: öğrenciye veya danışmana iletilecek yeni bir şey yok
        }
    }

    public async Task DocumentUploadedAsync(Document document, CancellationToken cancellationToken = default)
    {
        // Belge öğrenciye aittir; bildirim o anki AKTİF danışmana gider. Danışmanı yoksa atanınca listede görür.
        var advisorId = await db.AdvisorAssignments
            .Where(a => a.StudentId == document.StudentId && a.EndDate == null)
            .Select(a => (int?)a.AdvisorId)
            .SingleOrDefaultAsync(cancellationToken);
        if (advisorId is null)
        {
            return;
        }
        var studentName = await StudentNameAsync(document.StudentId, cancellationToken);
        AddForAdvisor(advisorId.Value, document.StudentId,
            NotificationTexts.DocumentUploaded(studentName, await DocumentLabelAsync(document, cancellationToken),
                document.ReplacesDocumentId is not null));
    }

    public async Task DocumentReviewedAsync(Document document, CancellationToken cancellationToken = default)
    {
        var label = await DocumentLabelAsync(document, cancellationToken);
        AddForStudent(document.StudentId, document.Status == DocumentStatus.CorrectionRequested
            ? NotificationTexts.DocumentCorrectionRequested(label)
            : NotificationTexts.DocumentReviewed(label));
    }

    public Task DocumentRequestedAsync(
        DocumentCategory category, IReadOnlyCollection<int> studentIds, CancellationToken cancellationToken = default)
    {
        var text = NotificationTexts.DocumentRequested(category.Name, category.OpensOn, category.ClosesOn, clock.Today);
        foreach (var studentId in studentIds.Distinct())
        {
            AddForStudent(studentId, text);
        }
        return Task.CompletedTask;
    }

    /// <summary>Kategoriye yüklenen belgede kategorinin adı, diğerlerinde tür adı.</summary>
    private async Task<string> DocumentLabelAsync(Document document, CancellationToken cancellationToken)
    {
        var categoryName = document.DocumentCategoryId is { } categoryId
            ? await db.DocumentCategories.Where(c => c.Id == categoryId).Select(c => c.Name).SingleOrDefaultAsync(cancellationToken)
            : null;
        return NotificationTexts.DocumentLabel(document.Type, categoryName);
    }

    public async Task AdvisorsChangedAsync(
        IReadOnlyCollection<AdvisorChange> changes, IReadOnlyDictionary<int, int> cancelledAppointmentsByStudent,
        CancellationToken cancellationToken = default)
    {
        if (changes.Count == 0)
        {
            return;
        }
        var advisorIds = changes.Select(c => c.NewAdvisorId).Distinct().ToList();
        var names = await db.Advisors.AsNoTracking()
            .Where(a => advisorIds.Contains(a.Id))
            .Select(a => new { a.Id, Name = a.Title + " " + a.FirstName + " " + a.LastName })
            .ToDictionaryAsync(a => a.Id, a => a.Name, cancellationToken);

        foreach (var change in changes)
        {
            AddForStudent(change.StudentId, NotificationTexts.AdvisorChanged(
                names[change.NewAdvisorId], cancelledAppointmentsByStudent.GetValueOrDefault(change.StudentId)));
        }

        // Yeni danışmana gün içi tek özet ("3 yeni öğrenci atandı")
        foreach (var group in changes.GroupBy(c => c.NewAdvisorId))
        {
            await UpsertSummaryAsync(group.Key, NotificationRules.AssignedGroup, group.Select(c => c.StudentId), [],
                payload => NotificationTexts.StudentsAssigned(payload.StudentIds.Count), cancellationToken);
        }
    }

    public async Task AlertsOpenedAsync(
        IReadOnlyCollection<(int StudentId, AlertType Type)> alerts, CancellationToken cancellationToken = default)
    {
        if (alerts.Count == 0)
        {
            return;
        }
        var studentIds = alerts.Select(a => a.StudentId).Distinct().ToList();
        // Uyarıları yalnız aktif danışman görür (K-34); danışmanı olmayan veya pasif öğrencinin uyarısı bildirim üretmez
        var advisors = await db.AdvisorAssignments.AsNoTracking()
            .Where(a => studentIds.Contains(a.StudentId) && a.EndDate == null && a.Student.IsActive)
            .Select(a => new { a.StudentId, a.AdvisorId })
            .ToDictionaryAsync(a => a.StudentId, a => a.AdvisorId, cancellationToken);

        foreach (var group in alerts.Where(a => advisors.ContainsKey(a.StudentId)).GroupBy(a => advisors[a.StudentId]))
        {
            await UpsertSummaryAsync(group.Key, NotificationRules.AlertsGroup, group.Select(a => a.StudentId), group.Select(a => a.Type),
                payload => NotificationTexts.AlertsSummary(payload.StudentIds.Count, payload.AlertTypes), cancellationToken);
        }
    }

    public async Task SyncFailedAsync(DateTime startedAtUtc, CancellationToken cancellationToken = default)
    {
        const string role = Roles.SystemAdmin;
        const string key = NotificationRules.SyncFailedGroup;
        var existing = db.Notifications.Local.FirstOrDefault(n => n.RecipientRole == role && n.GroupKey == key && n.ReadAt == null)
            ?? await db.Notifications.FirstOrDefaultAsync(n => n.RecipientRole == role && n.GroupKey == key && n.ReadAt == null, cancellationToken);

        var failures = NotificationRules.ParseFailureCount(existing?.Payload) + 1;
        var content = NotificationTexts.SyncFailed(TimeZoneInfo.ConvertTimeFromUtc(startedAtUtc, clock.TimeZone), failures);
        if (existing is null)
        {
            var created = Create(content, studentId: null, advisorId: null, relatedStudentId: null);
            created.RecipientRole = role;
            created.GroupKey = key;
            created.Payload = failures.ToString(System.Globalization.CultureInfo.InvariantCulture);
            db.Notifications.Add(created);
            return;
        }
        existing.Title = content.Title;
        existing.Body = content.Body;
        existing.Payload = failures.ToString(System.Globalization.CultureInfo.InvariantCulture);
        existing.UpdatedAt = clock.UtcNow;
    }

    /// <summary>
    /// Gün içi özet: danışmanın bugünkü okunmamış özeti varsa birleştirilip güncellenir, yoksa (veya okunduysa) yenisi açılır.
    /// Yeni eklenen ama henüz kaydedilmemiş özet de (aynı istek içinde ikinci çağrı) bulunur.
    /// </summary>
    private async Task UpsertSummaryAsync(
        int advisorId, string group, IEnumerable<int> studentIds, IEnumerable<AlertType> types,
        Func<SummaryPayload, NotificationText> text, CancellationToken cancellationToken)
    {
        var key = NotificationRules.GroupKey(group, clock.Today);
        var existing = db.Notifications.Local.FirstOrDefault(n => n.RecipientAdvisorId == advisorId && n.GroupKey == key && n.ReadAt == null)
            ?? await db.Notifications.FirstOrDefaultAsync(
                n => n.RecipientAdvisorId == advisorId && n.GroupKey == key && n.ReadAt == null, cancellationToken);

        var payload = NotificationRules.Merge(NotificationRules.Deserialize(existing?.Payload), studentIds, types);
        var content = text(payload);
        if (existing is null)
        {
            var created = Create(content, studentId: null, advisorId: advisorId, relatedStudentId: null);
            created.GroupKey = key;
            created.Payload = NotificationRules.Serialize(payload);
            db.Notifications.Add(created);
            return;
        }
        existing.Title = content.Title;
        existing.Body = content.Body;
        existing.Payload = NotificationRules.Serialize(payload);
        existing.UpdatedAt = clock.UtcNow;
    }

    private void AddForStudent(int studentId, NotificationText text) =>
        db.Notifications.Add(Create(text, studentId, advisorId: null, relatedStudentId: studentId));

    private void AddForAdvisor(int advisorId, int relatedStudentId, NotificationText text) =>
        db.Notifications.Add(Create(text, studentId: null, advisorId, relatedStudentId));

    private Notification Create(NotificationText text, int? studentId, int? advisorId, int? relatedStudentId)
    {
        var now = clock.UtcNow;
        return new Notification
        {
            RecipientStudentId = studentId,
            RecipientAdvisorId = advisorId,
            RelatedStudentId = relatedStudentId,
            Type = text.Type,
            Title = Truncate(text.Title, NotificationRules.TitleMaxLength),
            Body = Truncate(text.Body, NotificationRules.BodyMaxLength),
            Link = text.Link,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    private Task<string> StudentNameAsync(int studentId, CancellationToken cancellationToken) =>
        db.Students.AsNoTracking().Where(s => s.Id == studentId).Select(s => s.FirstName + " " + s.LastName).SingleAsync(cancellationToken);

    private Task<string> AdvisorNameAsync(int advisorId, CancellationToken cancellationToken) =>
        db.Advisors.AsNoTracking().Where(a => a.Id == advisorId)
            .Select(a => a.Title + " " + a.FirstName + " " + a.LastName).SingleAsync(cancellationToken);

    private static string Truncate(string text, int max) => text.Length <= max ? text : text[..(max - 1)] + "…";
}
