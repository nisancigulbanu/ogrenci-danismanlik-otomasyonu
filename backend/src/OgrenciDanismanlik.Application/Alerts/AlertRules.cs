using OgrenciDanismanlik.Application.Curricula;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Alerts;

/// <summary>Bir uyarıyı tekil olarak tanımlayan anahtar: aynı koşul için tek kayıt tutulur.</summary>
public sealed record AlertKey(int StudentId, AlertType Type, int TermId, int? CourseId);

/// <summary>Bölümün eşik değerleri.</summary>
public sealed record AlertThresholds(decimal GpaThreshold, int AbsenceMarginWeeks, int RepeatAttemptThreshold, int MissingCourseThreshold);

/// <summary>Değerlendirme sonucu: açılacak yeni uyarılar, yeniden açılacaklar ve kapanacaklar.</summary>
public sealed record AlertReconciliation(IReadOnlyList<AlertKey> ToCreate, IReadOnlyList<Alert> ToReopen, IReadOnlyList<Alert> ToResolve);

/// <summary>
/// Uyarı kuralları (rapor F7, Senaryo 6). Veritabanına ve saate bağımlı değildir; birim testiyle sınanır.
/// </summary>
public static class AlertRules
{
    public const decimal MaxGpaThreshold = 4.00m;
    public const int MaxAbsenceMarginWeeks = 10;
    public const int MinRepeatAttemptThreshold = 2;
    public const int MaxRepeatAttemptThreshold = 10;
    public const int MaxMissingCourseThreshold = 20;

    /// <summary>
    /// Bölüm ayar kaydı yoksa: GANO 2.00 altı, sınıra 1 hafta kala, dersin 3. alınışı ("ikinci tekrar"),
    /// geride kalmış ve bu dönem açık en az 1 zorunlu ders.
    /// </summary>
    public static readonly AlertThresholds Defaults = new(2.00m, 1, 3, 1);

    /// <summary>GANO eşiğin altında mı? Eşitlik uyarı değildir ("2.00 altı"). GANO'su olmayan (ilk dönem) öğrenci uyarı almaz.</summary>
    public static bool IsLowGpa(decimal? gpa, decimal threshold) => gpa is { } value && value < threshold;

    /// <summary>
    /// Devamsızlık sınırına "marj" hafta veya daha az kaldı mı (sınır aşılmışsa da evet)?
    /// OBİS'te devamsızlık tutulmayan derslerde (boş değer) uyarı üretilmez.
    /// </summary>
    public static bool IsAbsenceNearLimit(int? absenceCount, int? absenceLimit, int marginWeeks) =>
        absenceCount is { } count && absenceLimit is { } limit && limit - count <= marginWeeks;

    /// <summary>Ders eşikteki sayıda veya daha fazla kez mi alınıyor? (1 = ilk alış.)</summary>
    public static bool IsRepeatOverThreshold(int attemptNumber, int threshold) => attemptNumber >= threshold;

    /// <summary>Eşikleri doğrular; geçerliyse null, değilse Türkçe hata mesajı.</summary>
    public static string? ValidateThresholds(AlertThresholds thresholds)
    {
        if (thresholds.GpaThreshold <= 0 || thresholds.GpaThreshold > MaxGpaThreshold)
        {
            return $"GANO eşiği 0.00'dan büyük ve en fazla {MaxGpaThreshold:0.00} olmalıdır.";
        }
        if (decimal.Round(thresholds.GpaThreshold, 2) != thresholds.GpaThreshold)
        {
            return "GANO eşiği en fazla iki ondalık basamak içerebilir.";
        }
        if (thresholds.AbsenceMarginWeeks is < 0 or > MaxAbsenceMarginWeeks)
        {
            return $"Devamsızlık uyarı aralığı 0 ile {MaxAbsenceMarginWeeks} hafta arasında olmalıdır.";
        }
        if (thresholds.RepeatAttemptThreshold is < MinRepeatAttemptThreshold or > MaxRepeatAttemptThreshold)
        {
            return $"Ders tekrarı eşiği {MinRepeatAttemptThreshold} ile {MaxRepeatAttemptThreshold} arasında olmalıdır.";
        }
        if (thresholds.MissingCourseThreshold is < 1 or > MaxMissingCourseThreshold)
        {
            return $"Eksik ders eşiği 1 ile {MaxMissingCourseThreshold} arasında olmalıdır.";
        }
        return null;
    }

    /// <summary>
    /// Mevcut uyarıları, şu an koşulu sağlayan anahtarlarla karşılaştırır:
    /// - koşulu sağlayıp kaydı olmayan → yeni uyarı
    /// - koşulu sağlayıp kapanmış kaydı olan → yeniden açılır (aynı dönemde koşul geri döndü)
    /// - koşulu artık sağlamayan açık/görüşülmüş kayıt → kapanır
    /// - koşulu sağlayan açık/görüşülmüş kayıt → olduğu gibi kalır (görüşüldü bilgisi korunur)
    /// </summary>
    public static AlertReconciliation Reconcile(IEnumerable<Alert> existing, IReadOnlySet<AlertKey> triggered)
    {
        var byKey = existing.ToDictionary(Key);
        var toCreate = triggered.Where(k => !byKey.ContainsKey(k)).ToList();
        var toReopen = byKey.Where(e => e.Value.ResolvedAt is not null && triggered.Contains(e.Key)).Select(e => e.Value).ToList();
        var toResolve = byKey.Where(e => e.Value.ResolvedAt is null && !triggered.Contains(e.Key)).Select(e => e.Value).ToList();
        return new AlertReconciliation(toCreate, toReopen, toResolve);
    }

    /// <summary>Değerlendirme sonucunu kayıtlara uygular; yeni uyarı nesnelerini döner (eklemek çağırana kalır).</summary>
    public static IReadOnlyList<Alert> Apply(AlertReconciliation plan, DateTime nowUtc)
    {
        foreach (var alert in plan.ToReopen)
        {
            alert.ResolvedAt = null;
            alert.DiscussedAt = null;
            alert.DiscussedInMeetingNoteId = null;
            alert.CreatedAt = nowUtc;
        }
        foreach (var alert in plan.ToResolve)
        {
            alert.ResolvedAt = nowUtc;
        }
        return plan.ToCreate
            .Select(k => new Alert { StudentId = k.StudentId, Type = k.Type, TermId = k.TermId, CourseId = k.CourseId, CreatedAt = nowUtc })
            .ToList();
    }

    /// <summary>
    /// Bu dönem değerlendirilecek mevcut uyarılar. Yaz döneminde eksik ders uyarıları kapsam dışıdır: ne kapanır ne yeniden
    /// açılır; güz başında yeniden değerlendirilir (CurriculumRules.EvaluatesMissingCourses).
    /// </summary>
    public static IEnumerable<Alert> ReconcilableAlerts(IEnumerable<Alert> existing, TermSeason currentSeason) =>
        CurriculumRules.EvaluatesMissingCourses(currentSeason)
            ? existing
            : existing.Where(a => a.Type != AlertType.MissingMandatoryCourses);

    public static AlertKey Key(Alert alert) => new(alert.StudentId, alert.Type, alert.TermId, alert.CourseId);
}
