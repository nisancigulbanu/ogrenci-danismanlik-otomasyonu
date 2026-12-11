using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.MeetingNotes;

/// <summary>
/// Görüşmeler Excel'inin bir satırı (8.4): bir görüşme notu. Not metinleri (özet, karar, sonraki adım, takip nedeni)
/// her zaman girer (kullanıcı kararı, K-161); danışman ve bölüm başkanı bunları ekranda da görür.
/// DiscussedAlerts: notta ele alınan uyarıların okunur adı (ör. "Düşük GANO (2025 Güz)").
/// </summary>
public sealed record MeetingNoteExportRow(
    string StudentNumber,
    string StudentName,
    int ClassYear,
    DateOnly MeetingDate,
    MeetingType MeetingType,
    MeetingTopic Topic,
    string AuthorName,
    string Summary,
    string? Decision,
    string? NextStep,
    bool IsSharedWithStudent,
    bool RequiresFollowUp,
    string? FollowUpReason,
    DateOnly? NextMeetingDate,
    IReadOnlyList<string> DiscussedAlerts,
    string? TopicTitle = null);

/// <summary>"Öğrenci özeti" sayfasının bir satırı: aralıkta hiç görüşülmemiş öğrenci de 0 ile yer alır.</summary>
public sealed record MeetingNoteExportStudent(
    string StudentNumber,
    string FullName,
    string? AdvisorName,
    int MeetingCount,
    DateOnly? LastMeetingDate,
    bool RequiresAttention);

/// <summary>Excel'e yazılacak her şey: görüşmeler, öğrenci özeti ve seçilen tarih aralığı (boşsa sınırsız).</summary>
public sealed record MeetingNoteExport(
    IReadOnlyList<MeetingNoteExportRow> Notes,
    IReadOnlyList<MeetingNoteExportStudent> Students,
    DateOnly? From,
    DateOnly? To);

/// <summary>Görüşmeler Excel dosyasını üretir (Infrastructure, ClosedXML).</summary>
public interface IMeetingNoteExcelWriter
{
    byte[] Write(MeetingNoteExport export, DateTime generatedAtLocal);
}

/// <summary>Görüşmeler Excel'inin saf kuralları (birim testli).</summary>
public static class MeetingNoteExportRules
{
    /// <summary>Tek dosyadaki en fazla görüşme: yalnızca sunucuyu korumak için (bölüm başına birkaç bin not beklenir).</summary>
    public const int MaxRows = 10_000;

    public static string? ValidateRange(DateOnly? from, DateOnly? to) =>
        from is { } f && to is { } t && f > t ? "Başlangıç tarihi bitiş tarihinden sonra olamaz." : null;

    public static string? ValidateCount(int count, int max = MaxRows) =>
        count > max ? "Çok fazla görüşme var; tarih aralığını ya da filtreleri daraltın." : null;

    /// <summary>İşlem kaydı için aralığın kısa gösterimi (ör. "2026-09-15..2027-01-31", "tümü").</summary>
    public static string DescribeRange(DateOnly? from, DateOnly? to) =>
        from is null && to is null ? "tümü" : $"{from:yyyy-MM-dd}..{to:yyyy-MM-dd}";
}
