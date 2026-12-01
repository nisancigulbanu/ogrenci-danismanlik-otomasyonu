using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Notifications;
using OgrenciDanismanlik.Application.Settings;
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
/// Uyarı üretimi (rapor Senaryo 6, 8.6 adım 6). OBİS senkronizasyonundan sonra ve bölümün GANO eşiği değişince çalışır.
/// Yalnızca OBİS'te aktif ve öğrenimi süren (Active) öğrenciler için güncel dönem değerlendirilir; diğerlerinin açık
/// uyarıları kapanır. Önceki dönemlerden kalan açık uyarılar da kapanır (her dönem kendi uyarısını üretir).
/// </summary>
public class AlertEvaluator(
    IApplicationDbContext db, ITermCalendar termCalendar, TimeProvider time, INotifier notifier) : IAlertEvaluator
{
    public async Task<AlertEvaluationResult> EvaluateAsync(int? departmentId = null, bool notify = true, CancellationToken cancellationToken = default)
    {
        var term = await termCalendar.GetCurrentTermAsync(cancellationToken);
        if (term is null)
        {
            return new AlertEvaluationResult(0, 0, 0);
        }

        var settings = await db.GetAllDepartmentSettingsAsync(cancellationToken);

        var students = await db.Students.AsNoTracking()
            .Where(s => departmentId == null || s.DepartmentId == departmentId)
            .Where(s => s.IsActive && s.Status == StudentStatus.Active)
            .Select(s => new { s.Id, s.DepartmentId, s.Gpa })
            .ToListAsync(cancellationToken);

        var triggered = students
            .Where(s => AlertRules.IsLowGpa(s.Gpa, settings.GetValueOrDefault(s.DepartmentId, DepartmentSettingsRules.Defaults).GpaThreshold))
            .Select(s => new AlertKey(s.Id, AlertType.LowGpa, term.Id))
            .ToHashSet();

        // Kapsamdaki tüm açık uyarılar (hangi dönemden olursa olsun) + bu dönemin kapanmış uyarıları (yeniden açılabilir)
        var existing = await db.Alerts
            .Where(a => departmentId == null || a.Student.DepartmentId == departmentId)
            .Where(a => a.ResolvedAt == null || a.TermId == term.Id)
            .ToListAsync(cancellationToken);

        var plan = AlertRules.Reconcile(existing, triggered);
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
