using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Notifications;
using OgrenciDanismanlik.Application.Curricula;
using OgrenciDanismanlik.Application.Terms;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Alerts;

public interface IAlertEvaluator
{
    /// <summary>
    /// Uyarı kurallarını güncel OBİS verisiyle yeniden değerlendirir (departmentId boşsa tüm bölümler).
    /// Tekrar çalıştırılabilir: koşulu süren uyarılar olduğu gibi kalır, kopya oluşmaz.
    /// </summary>
    /// <param name="notify">false: ilk kurulum ve açılış değerlendirmesi; yeni uyarılar için bildirim üretilmez.</param>
    Task<AlertEvaluationResult> EvaluateAsync(int? departmentId = null, bool notify = true, CancellationToken cancellationToken = default);
}

/// <summary>
/// Uyarı üretimi (rapor Senaryo 6, 8.6 adım 6). OBİS senkronizasyonundan sonra ve bölüm eşikleri değişince çalışır.
/// Yalnızca OBİS'te aktif ve öğrenimi süren (Active) öğrenciler için güncel dönem değerlendirilir; diğerlerinin açık
/// uyarıları kapanır. Önceki dönemlerden kalan açık uyarılar da kapanır (her dönem kendi uyarısını üretir).
/// </summary>
public class AlertEvaluator(
    IApplicationDbContext db, ITermCalendar termCalendar, ICurriculumProgressCalculator curriculumProgress, TimeProvider time,
    INotifier notifier) : IAlertEvaluator
{
    public async Task<AlertEvaluationResult> EvaluateAsync(int? departmentId = null, bool notify = true, CancellationToken cancellationToken = default)
    {
        var term = await termCalendar.GetCurrentTermAsync(cancellationToken);
        if (term is null)
        {
            return new AlertEvaluationResult(0, 0, 0);
        }

        var thresholds = await db.DepartmentAlertSettings.AsNoTracking()
            .ToDictionaryAsync(s => s.DepartmentId,
                s => new AlertThresholds(s.GpaThreshold, s.AbsenceMarginWeeks, s.RepeatAttemptThreshold, s.MissingCourseThreshold),
                cancellationToken);

        var students = await db.Students.AsNoTracking()
            .Where(s => departmentId == null || s.DepartmentId == departmentId)
            .Where(s => s.IsActive && s.Status == StudentStatus.Active)
            .Select(s => new
            {
                s.Id,
                s.DepartmentId,
                s.Gpa,
                Courses = s.Enrollments
                    .Where(e => e.TermId == term.Id)
                    .Select(e => new { e.CourseId, e.AttemptNumber, e.AbsenceCount, e.AbsenceLimit })
                    .ToList()
            })
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        var triggered = new HashSet<AlertKey>();
        foreach (var student in students)
        {
            var t = thresholds.GetValueOrDefault(student.DepartmentId, AlertRules.Defaults);
            if (AlertRules.IsLowGpa(student.Gpa, t.GpaThreshold))
            {
                triggered.Add(new AlertKey(student.Id, AlertType.LowGpa, term.Id, null));
            }
            foreach (var course in student.Courses)
            {
                if (AlertRules.IsAbsenceNearLimit(course.AbsenceCount, course.AbsenceLimit, t.AbsenceMarginWeeks))
                {
                    triggered.Add(new AlertKey(student.Id, AlertType.AbsenceNearLimit, term.Id, course.CourseId));
                }
                if (AlertRules.IsRepeatOverThreshold(course.AttemptNumber, t.RepeatAttemptThreshold))
                {
                    triggered.Add(new AlertKey(student.Id, AlertType.CourseRepeat, term.Id, course.CourseId));
                }
            }
        }

        // Eksik zorunlu dersler (müfredata göre): yalnızca güz ve bahar dönemlerinde (yaz isteğe bağlı)
        if (CurriculumRules.EvaluatesMissingCourses(term.Season) && students.Count > 0)
        {
            var progress = await curriculumProgress.CalculateAsync(students.Select(s => s.Id).ToList(), term, cancellationToken);
            foreach (var student in students)
            {
                var p = progress[student.Id];
                var t = thresholds.GetValueOrDefault(student.DepartmentId, AlertRules.Defaults);
                if (p.HasCurriculum && CurriculumRules.CountForAlert(p.Missing) >= t.MissingCourseThreshold)
                {
                    triggered.Add(new AlertKey(student.Id, AlertType.MissingMandatoryCourses, term.Id, null));
                }
            }
        }

        // Kapsamdaki tüm açık uyarılar (hangi dönemden olursa olsun) + bu dönemin kapanmış uyarıları (yeniden açılabilir)
        var existing = await db.Alerts
            .Where(a => departmentId == null || a.Student.DepartmentId == departmentId)
            .Where(a => a.ResolvedAt == null || a.TermId == term.Id)
            .ToListAsync(cancellationToken);

        var plan = AlertRules.Reconcile(AlertRules.ReconcilableAlerts(existing, term.Season), triggered);
        db.Alerts.AddRange(AlertRules.Apply(plan, time.GetUtcNow().UtcDateTime));
        if (notify)
        {
            // Yalnız değerlendirmede açılan / yeniden açılan uyarılar; aktif danışman başına gün içi özet.
            // (Görüşme notu silinince uyarının yeniden açılması MeetingNoteService'tedir ve bildirim üretmez.)
            await notifier.AlertsOpenedAsync(
                plan.ToCreate.Select(k => (k.StudentId, k.Type)).Concat(plan.ToReopen.Select(a => (a.StudentId, a.Type))).ToList(),
                cancellationToken);
        }
        await db.SaveChangesAsync(cancellationToken);

        return new AlertEvaluationResult(plan.ToCreate.Count, plan.ToReopen.Count, plan.ToResolve.Count);
    }
}

/// <summary>Bölüm eşiklerini okuma (kayıt yoksa varsayılanlar).</summary>
public static class AlertThresholdQueries
{
    public static async Task<AlertThresholds> GetThresholdsAsync(
        this IApplicationDbContext db, int departmentId, CancellationToken cancellationToken = default) =>
        await db.DepartmentAlertSettings.AsNoTracking()
            .Where(s => s.DepartmentId == departmentId)
            .Select(s => new AlertThresholds(s.GpaThreshold, s.AbsenceMarginWeeks, s.RepeatAttemptThreshold, s.MissingCourseThreshold))
            .SingleOrDefaultAsync(cancellationToken)
        ?? AlertRules.Defaults;
}
