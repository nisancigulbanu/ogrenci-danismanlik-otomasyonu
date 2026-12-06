using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Settings;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.Application.Alerts;

public interface IAlertService
{
    Task<ServiceResult<StudentAlerts>> GetStudentAlertsAsync(int studentId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Uyarıların görüntülenmesi: öğrencinin aktif danışmanı ve bölüm yetkilisi (salt okunur) görür; öğrenci ve sistem
/// yöneticisi görmez. GANO eşiği bölüm ayarlarındadır (DepartmentSettingsService).
/// </summary>
public class AlertService(
    IApplicationDbContext db,
    IStudentAccessPolicy accessPolicy,
    ICurrentUser currentUser) : IAlertService
{
    public async Task<ServiceResult<StudentAlerts>> GetStudentAlertsAsync(int studentId, CancellationToken cancellationToken = default)
    {
        // Danışman aktif öğrencisinin, bölüm yetkilisi kendi bölümündeki öğrencinin uyarılarını görür (sınır erişim politikasında)
        if (!currentUser.IsInRole(Roles.Advisor) && !currentUser.IsInRole(Roles.DepartmentAdmin))
        {
            return Fail<StudentAlerts>(ServiceError.Forbidden, "Uyarıları yalnızca öğrencinin danışmanı ve bölüm yetkilisi görebilir.");
        }
        switch (await accessPolicy.CheckDetailAccessAsync(studentId, cancellationToken))
        {
            case StudentAccessResult.NotFound:
                return Fail<StudentAlerts>(ServiceError.NotFound, "Öğrenci bulunamadı.");
            case StudentAccessResult.Forbidden:
                return Fail<StudentAlerts>(ServiceError.Forbidden, "Bu öğrencinin uyarılarını görme yetkiniz yok.");
        }

        var student = await db.Students.AsNoTracking()
            .Where(s => s.Id == studentId)
            .Select(s => new { s.DepartmentId, s.Gpa })
            .SingleAsync(cancellationToken);

        // GANO uyarıda saklanmaz; öğrencinin o anki (senkronize) değeri gösterilir
        var items = await db.Alerts.AsNoTracking()
            .Where(a => a.StudentId == studentId && a.ResolvedAt == null)
            .OrderBy(a => a.DiscussedAt == null ? 0 : 1)
            .ThenByDescending(a => a.CreatedAt)
            .Select(a => new
            {
                a.Id, a.Type, a.CreatedAt, a.DiscussedAt,
                DiscussedMeetingDate = a.DiscussedInMeetingNote == null ? (DateOnly?)null : a.DiscussedInMeetingNote.MeetingDate
            })
            .ToListAsync(cancellationToken);

        var followUp = await db.MeetingNotes.AsNoTracking()
            .Where(n => n.StudentId == studentId)
            .OrderByDescending(n => n.MeetingDate).ThenByDescending(n => n.Id)
            .Select(n => new { n.Id, n.MeetingDate, n.NextMeetingDate, n.RequiresFollowUp, n.FollowUpReason })
            .FirstOrDefaultAsync(cancellationToken);

        var settings = await db.GetDepartmentSettingsAsync(student.DepartmentId, cancellationToken);
        return ServiceResult<StudentAlerts>.Ok(new StudentAlerts(
            items.Select(a => new StudentAlertItem(
                a.Id, a.Type,
                a.Type == Domain.Enums.AlertType.LowGpa ? student.Gpa : null,
                a.CreatedAt, a.DiscussedAt, a.DiscussedMeetingDate)).ToList(),
            followUp is { RequiresFollowUp: true } ? new FollowUpInfo(followUp.Id, followUp.MeetingDate, followUp.NextMeetingDate, followUp.FollowUpReason) : null,
            settings.GpaThreshold));
    }

    private static ServiceResult<T> Fail<T>(ServiceError error, string message) => ServiceResult<T>.Fail(error, message);
}
