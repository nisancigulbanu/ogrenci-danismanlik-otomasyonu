using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Curricula;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Application.Terms;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Application.Alerts;

public interface IAlertService
{
    Task<ServiceResult<StudentAlerts>> GetStudentAlertsAsync(int studentId, CancellationToken cancellationToken = default);
    Task<ServiceResult<AlertSettings>> GetSettingsAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<AlertSettingsUpdateResult>> UpdateSettingsAsync(AlertSettingsRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// Uyarıların görüntülenmesi ve bölüm eşikleri.
/// - Uyarıları yalnızca öğrencinin aktif danışmanı görür (öğrenci, bölüm yetkilisi ve sistem yöneticisi görmez).
/// - Eşikleri yalnızca bölüm yetkilisi, yalnızca kendi bölümü için değiştirir; değişince bölüm yeniden değerlendirilir.
/// </summary>
public class AlertService(
    IApplicationDbContext db,
    IStudentAccessPolicy accessPolicy,
    ICurrentUser currentUser,
    IAlertEvaluator evaluator,
    ICurriculumProgressCalculator curriculumProgress,
    ITermCalendar termCalendar,
    TimeProvider time) : IAlertService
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

        // Değerler uyarıda saklanmaz; uyarının dönemine ait ders kaydından o anki haliyle okunur
        var items = await db.Alerts.AsNoTracking()
            .Where(a => a.StudentId == studentId && a.ResolvedAt == null)
            .OrderBy(a => a.DiscussedAt == null ? 0 : 1)
            .ThenByDescending(a => a.CreatedAt)
            .Select(a => new
            {
                a.Id, a.Type, CourseCode = a.Course == null ? null : a.Course.Code, CourseName = a.Course == null ? null : a.Course.Name,
                Enrollment = db.StudentCourseEnrollments
                    .Where(e => e.StudentId == a.StudentId && e.TermId == a.TermId && e.CourseId == a.CourseId)
                    .Select(e => new { e.AbsenceCount, e.AbsenceLimit, e.AttemptNumber })
                    .FirstOrDefault(),
                a.CreatedAt, a.DiscussedAt,
                DiscussedMeetingDate = a.DiscussedInMeetingNote == null ? (DateOnly?)null : a.DiscussedInMeetingNote.MeetingDate
            })
            .ToListAsync(cancellationToken);

        var followUp = await db.MeetingNotes.AsNoTracking()
            .Where(n => n.StudentId == studentId)
            .OrderByDescending(n => n.MeetingDate).ThenByDescending(n => n.Id)
            .Select(n => new { n.Id, n.MeetingDate, n.NextMeetingDate, n.RequiresFollowUp })
            .FirstOrDefaultAsync(cancellationToken);

        // Eksik ders uyarısında hangi derslerin sayıldığı saklanmaz; müfredattan o anki haliyle hesaplanır
        IReadOnlyList<string>? missingCodes = null;
        if (items.Any(a => a.Type == Domain.Enums.AlertType.MissingMandatoryCourses))
        {
            var term = await termCalendar.GetCurrentTermAsync(cancellationToken);
            var progress = (await curriculumProgress.CalculateAsync([studentId], term, cancellationToken))[studentId];
            missingCodes = progress.Missing
                .Where(m => m.IsOverdue && m.IsOfferedThisTerm && m.Status != MissingCourseStatus.EnrolledNow)
                .Select(m => m.Code)
                .ToList();
        }

        var thresholds = await db.GetThresholdsAsync(student.DepartmentId, cancellationToken);
        return ServiceResult<StudentAlerts>.Ok(new StudentAlerts(
            items.Select(a => new StudentAlertItem(
                a.Id, a.Type, a.CourseCode, a.CourseName,
                a.Type == Domain.Enums.AlertType.LowGpa ? student.Gpa : null,
                a.Enrollment?.AbsenceCount, a.Enrollment?.AbsenceLimit, a.Enrollment?.AttemptNumber,
                a.CreatedAt, a.DiscussedAt, a.DiscussedMeetingDate,
                a.Type == Domain.Enums.AlertType.MissingMandatoryCourses ? missingCodes : null)).ToList(),
            followUp is { RequiresFollowUp: true } ? new FollowUpInfo(followUp.Id, followUp.MeetingDate, followUp.NextMeetingDate) : null,
            thresholds.GpaThreshold));
    }

    public async Task<ServiceResult<AlertSettings>> GetSettingsAsync(CancellationToken cancellationToken = default)
    {
        if (DepartmentId() is not { } departmentId)
        {
            return Forbidden<AlertSettings>();
        }
        var entity = await db.DepartmentAlertSettings.AsNoTracking()
            .SingleOrDefaultAsync(s => s.DepartmentId == departmentId, cancellationToken);
        return ServiceResult<AlertSettings>.Ok(ToSettings(entity));
    }

    public async Task<ServiceResult<AlertSettingsUpdateResult>> UpdateSettingsAsync(
        AlertSettingsRequest request, CancellationToken cancellationToken = default)
    {
        if (DepartmentId() is not { } departmentId)
        {
            return Forbidden<AlertSettingsUpdateResult>();
        }
        var thresholds = new AlertThresholds(
            request.GpaThreshold, request.AbsenceMarginWeeks, request.RepeatAttemptThreshold, request.MissingCourseThreshold);
        if (AlertRules.ValidateThresholds(thresholds) is { } error)
        {
            return Fail<AlertSettingsUpdateResult>(ServiceError.Validation, error);
        }

        var entity = await db.DepartmentAlertSettings.SingleOrDefaultAsync(s => s.DepartmentId == departmentId, cancellationToken);
        if (entity is null)
        {
            entity = new DepartmentAlertSettings { DepartmentId = departmentId };
            db.DepartmentAlertSettings.Add(entity);
        }
        entity.GpaThreshold = thresholds.GpaThreshold;
        entity.AbsenceMarginWeeks = thresholds.AbsenceMarginWeeks;
        entity.RepeatAttemptThreshold = thresholds.RepeatAttemptThreshold;
        entity.MissingCourseThreshold = thresholds.MissingCourseThreshold;
        entity.UpdatedAt = time.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(cancellationToken);   // değişiklik audit log'a yazılır (IAuditedEntity)

        // Yeni eşikler hemen geçerli olsun: yalnızca bu bölüm yeniden değerlendirilir
        var evaluation = await evaluator.EvaluateAsync(departmentId, notify: true, cancellationToken);
        return ServiceResult<AlertSettingsUpdateResult>.Ok(new AlertSettingsUpdateResult(ToSettings(entity), evaluation));
    }

    private static AlertSettings ToSettings(DepartmentAlertSettings? entity) =>
        entity is null
            ? new AlertSettings(AlertRules.Defaults.GpaThreshold, AlertRules.Defaults.AbsenceMarginWeeks,
                AlertRules.Defaults.RepeatAttemptThreshold, AlertRules.Defaults.MissingCourseThreshold, IsDefault: true, UpdatedAt: null)
            : new AlertSettings(entity.GpaThreshold, entity.AbsenceMarginWeeks, entity.RepeatAttemptThreshold,
                entity.MissingCourseThreshold, IsDefault: false, entity.UpdatedAt);

    private int? DepartmentId() => currentUser.IsInRole(Roles.DepartmentAdmin) ? currentUser.DepartmentId : null;

    private static ServiceResult<T> Forbidden<T>() =>
        Fail<T>(ServiceError.Forbidden, "Uyarı eşiklerini yalnızca bölüm yetkilisi değiştirebilir.");

    private static ServiceResult<T> Fail<T>(ServiceError error, string message) => ServiceResult<T>.Fail(error, message);
}
