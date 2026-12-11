using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Documents;

/// <summary>Belge kategorilerinin ve dönem sonu arşivinin saf kuralları (8.6, birim testli).</summary>
public static class DocumentCategoryRules
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 300;

    /// <summary>Bir kategorinin en uzun açık kalma süresi (gün): bir akademik yıl.</summary>
    public const int MaxOpenDays = 366;

    /// <summary>Bir kategoriye en fazla öğrenci (form ve bildirim boyutu için üst sınır).</summary>
    public const int MaxStudents = 500;

    public static DocumentCategoryState StateOf(DateOnly opensOn, DateOnly closesOn, DateTime? closedAt, DateOnly today) =>
        closedAt is not null || today > closesOn ? DocumentCategoryState.Closed
        : today < opensOn ? DocumentCategoryState.Upcoming
        : DocumentCategoryState.Open;

    /// <summary>
    /// Kategori bilgileri: ad zorunlu, tarih aralığı düzgün ve en fazla bir yıl, en az bir öğrenci. Yeni kategoride (ya da
    /// son günü değiştirilirken) son gün geçmişte olamaz. Geçerliyse null, değilse Türkçe mesaj.
    /// </summary>
    public static string? Validate(
        string? name, string? description, DateOnly opensOn, DateOnly closesOn, int studentCount, DateOnly today,
        bool closesOnChanged = true)
    {
        var trimmed = DocumentRules.Normalize(name);
        if (trimmed is null)
        {
            return "Kategorinin adını yazın.";
        }
        if (trimmed.Length > NameMaxLength)
        {
            return $"Kategori adı en fazla {NameMaxLength} karakter olabilir.";
        }
        if (DocumentRules.Normalize(description) is { Length: > DescriptionMaxLength })
        {
            return $"Açıklama en fazla {DescriptionMaxLength} karakter olabilir.";
        }
        if (closesOn < opensOn)
        {
            return "Son gün, açılış gününden önce olamaz.";
        }
        if (closesOn.DayNumber - opensOn.DayNumber + 1 > MaxOpenDays)
        {
            return "Kategori en fazla bir yıl açık kalabilir.";
        }
        if (closesOnChanged && closesOn < today)
        {
            return "Son gün geçmişte olamaz.";
        }
        if (studentCount == 0)
        {
            return "Kategorinin açılacağı en az bir öğrenci seçin.";
        }
        return studentCount > MaxStudents ? $"Bir kategoriye en fazla {MaxStudents} öğrenci eklenebilir." : null;
    }

    /// <summary>
    /// Öğrencinin kategoriye ilk sürümü yükleyebilmesi: kategori açık olmalı. (Danışman ve seçilme denetimi serviste.)
    /// Düzeltilmiş sürüm kategori kapansa da yüklenebilir; düzeltmeyi danışman istemiştir.
    /// </summary>
    public static string? ValidateUpload(DocumentCategoryState state) => state switch
    {
        DocumentCategoryState.Upcoming => "Bu kategori henüz yüklemeye açılmadı.",
        DocumentCategoryState.Closed => "Bu kategorinin yükleme süresi doldu.",
        _ => null
    };

    /// <summary>
    /// Öğrencinin kategorideki durumu, yerine yenisi gönderilmemiş belgelerinin en yenisinden. Düzeltme istenmiş ve
    /// yenisi gönderilmiş belge sayılmaz (yenisinin durumu geçerlidir).
    /// </summary>
    public static CategorySubmissionStatus SubmissionStatus(IEnumerable<(DocumentStatus Status, DateTime UploadedAt, bool HasReplacement)> documents)
    {
        var latest = documents.Where(d => !d.HasReplacement).OrderByDescending(d => d.UploadedAt).FirstOrDefault();
        if (latest == default)
        {
            return CategorySubmissionStatus.NotSubmitted;
        }
        return latest.Status switch
        {
            DocumentStatus.Pending => CategorySubmissionStatus.Pending,
            DocumentStatus.Reviewed => CategorySubmissionStatus.Reviewed,
            _ => CategorySubmissionStatus.CorrectionRequested
        };
    }

    /// <summary>
    /// Dönem sonu arşivi: belge, yüklendiği gün içinde bulunulan dönemden önceyse ve iş bitmişse arşivdedir. İncelenmeyi
    /// bekleyen ve "düzeltme istendi" denip yenisi gönderilmemiş belge, iş bitene kadar listede kalır.
    /// </summary>
    public static bool IsArchived(DateOnly uploadedOn, DateOnly currentTermStart, DocumentStatus status, bool hasReplacement) =>
        uploadedOn < currentTermStart && IsSettled(status, hasReplacement);

    /// <summary>İşi bitmiş belge: incelendi ya da düzeltme istendi ve yenisi gönderildi.</summary>
    public static bool IsSettled(DocumentStatus status, bool hasReplacement) =>
        status == DocumentStatus.Reviewed || (status == DocumentStatus.CorrectionRequested && hasReplacement);
}
