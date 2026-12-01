using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Alerts;

/// <summary>Bir uyarıyı tekil olarak tanımlayan anahtar: aynı koşul için tek kayıt tutulur.</summary>
public sealed record AlertKey(int StudentId, AlertType Type, int TermId);

/// <summary>Değerlendirme sonucu: açılacak yeni uyarılar, yeniden açılacaklar ve kapanacaklar.</summary>
public sealed record AlertReconciliation(IReadOnlyList<AlertKey> ToCreate, IReadOnlyList<Alert> ToReopen, IReadOnlyList<Alert> ToResolve);

/// <summary>
/// Uyarı kuralları (rapor F7, Senaryo 6). Eşik bölüm ayarlarındadır (DepartmentSettingsRules).
/// Veritabanına ve saate bağımlı değildir; birim testiyle sınanır.
/// </summary>
public static class AlertRules
{
    /// <summary>GANO eşiğin altında mı? Eşitlik uyarı değildir ("2.00 altı"). GANO'su olmayan (ilk dönem) öğrenci uyarı almaz.</summary>
    public static bool IsLowGpa(decimal? gpa, decimal threshold) => gpa is { } value && value < threshold;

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
            .Select(k => new Alert { StudentId = k.StudentId, Type = k.Type, TermId = k.TermId, CreatedAt = nowUtc })
            .ToList();
    }

    public static AlertKey Key(Alert alert) => new(alert.StudentId, alert.Type, alert.TermId);
}
