using System.Text.Json;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Notifications;

/// <summary>Gün içi özetin birleştirilmiş içeriği: hangi öğrenciler, hangi uyarı türleri.</summary>
public sealed record SummaryPayload(IReadOnlyList<int> StudentIds, IReadOnlyList<AlertType> AlertTypes);

/// <summary>Bildirim özetlerinin saf kuralları (birim testli).</summary>
public static class NotificationRules
{
    public const int TitleMaxLength = 150;
    public const int BodyMaxLength = 500;
    public const int PayloadMaxLength = 2000;

    public const string AlertsGroup = "alerts";
    public const string AssignedGroup = "assigned";

    /// <summary>Sistem yöneticisi rol kutusundaki okunmamış senkronizasyon hatası bildiriminin anahtarı (günlük değil).</summary>
    public const string SyncFailedGroup = "sync-failed";

    /// <summary>Okunmuş bildirimlerin silinme süresi (gün), varsayılan.</summary>
    public const int DefaultRetentionDays = 90;

    /// <summary>Bu andan önce okunmuş bildirimler silinir; okunmamışlar hiç silinmez.</summary>
    public static DateTime RetentionCutoff(DateTime utcNow, int retentionDays) => utcNow.AddDays(-retentionDays);

    /// <summary>Okunmamış hata bildirimindeki ardışık hata sayısı (Payload düz sayı tutar); geçersizse 0.</summary>
    public static int ParseFailureCount(string? payload) =>
        int.TryParse(payload, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n) && n > 0 ? n : 0;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    /// <summary>Gün içi özet anahtarı, ör. "alerts:2026-11-21". Gün uygulamanın saat dilimindeki bugündür.</summary>
    public static string GroupKey(string group, DateOnly today) => $"{group}:{today:yyyy-MM-dd}";

    /// <summary>
    /// Önceki özetle yeni olayları birleştirir. Öğrenci ve tür kümeleri birleştirilir; sayı birleşik kümeden gelir,
    /// böylece aynı öğrencinin ikinci uyarısı veya ikinci ataması sayıyı artırmaz.
    /// </summary>
    public static SummaryPayload Merge(SummaryPayload? existing, IEnumerable<int> studentIds, IEnumerable<AlertType> alertTypes) =>
        new(
            (existing?.StudentIds ?? []).Concat(studentIds).Distinct().Order().ToList(),
            (existing?.AlertTypes ?? []).Concat(alertTypes).Distinct().Order().ToList());

    public static string Serialize(SummaryPayload payload)
    {
        var json = JsonSerializer.Serialize(payload, Json);
        // Çok büyük özetlerde (yüzlerce öğrenci) Id listesi kısaltılmaz ama sınır aşılırsa yalnızca sayımı korumak için kesilir
        return json.Length <= PayloadMaxLength
            ? json
            : JsonSerializer.Serialize(payload with { StudentIds = payload.StudentIds.Take(250).ToList() }, Json);
    }

    public static SummaryPayload? Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }
        try
        {
            return JsonSerializer.Deserialize<SummaryPayload>(json, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
