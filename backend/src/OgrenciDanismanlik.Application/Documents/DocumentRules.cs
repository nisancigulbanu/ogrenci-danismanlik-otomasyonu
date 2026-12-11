using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Documents;

/// <summary>Dosya imzasından tespit edilen tür.</summary>
public enum DocumentFileKind
{
    Pdf,
    Jpeg,
    Png
}

/// <summary>Ekranda gösterilen durum: saklanan durum + "yerine yenisi gönderildi" (saklanmaz).</summary>
public enum EffectiveDocumentStatus
{
    Pending,
    Reviewed,
    CorrectionRequested,

    /// <summary>Düzeltme istendi ve öğrenci düzeltilmiş sürümü gönderdi.</summary>
    Replaced
}

/// <summary>
/// Belge yüklemenin saf kuralları (veritabanından ve diskten bağımsız, birim testli).
/// Dosya türü uzantıya değil dosyanın ilk baytlarına (imza) bakılarak belirlenir; uzantı imzayla uyuşmalıdır.
/// </summary>
public static class DocumentRules
{
    public const long MaxFileBytes = 10 * 1024 * 1024;

    /// <summary>Bir öğrencinin aynı anda en fazla bekleyen belge sayısı (diskin doldurulmasına karşı güvenlik sınırı).</summary>
    public const int MaxPendingPerStudent = 10;

    public const int DescriptionMaxLength = 300;
    public const int FileNameMaxLength = 200;
    public const int ReviewNoteMaxLength = 500;

    /// <summary>İmzayı okumak için gereken bayt sayısı.</summary>
    public const int HeaderLength = 8;

    private static readonly byte[] PdfSignature = "%PDF-"u8.ToArray();
    private static readonly byte[] JpegSignature = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Dosyanın ilk baytlarından türü bulur; tanınmayan içerik için null.</summary>
    public static DocumentFileKind? DetectFileKind(ReadOnlySpan<byte> header) =>
        header.StartsWith(PdfSignature) ? DocumentFileKind.Pdf
        : header.StartsWith(PngSignature) ? DocumentFileKind.Png
        : header.StartsWith(JpegSignature) ? DocumentFileKind.Jpeg
        : null;

    public static string ContentTypeOf(DocumentFileKind kind) => kind switch
    {
        DocumentFileKind.Pdf => "application/pdf",
        DocumentFileKind.Jpeg => "image/jpeg",
        _ => "image/png"
    };

    /// <summary>Dosya adı uzantısının beklediği tür (büyük/küçük harf fark etmez); desteklenmeyen uzantı için null.</summary>
    public static DocumentFileKind? KindFromExtension(string fileName) =>
        Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".pdf" => DocumentFileKind.Pdf,
            ".jpg" or ".jpeg" => DocumentFileKind.Jpeg,
            ".png" => DocumentFileKind.Png,
            _ => null
        };

    /// <summary>Dosya denetimi: boş değil, en fazla 10 MB, uzantı desteklenen türde ve içerik imzasıyla aynı.</summary>
    public static string? ValidateFile(string fileName, long sizeBytes, DocumentFileKind? detected)
    {
        if (sizeBytes <= 0)
        {
            return "Dosya boş.";
        }
        if (sizeBytes > MaxFileBytes)
        {
            return "Dosya en fazla 10 MB olabilir.";
        }
        var expected = KindFromExtension(fileName);
        if (expected is null)
        {
            return "Yalnızca PDF, JPG veya PNG dosyası yüklenebilir.";
        }
        return detected == expected
            ? null
            : "Dosyanın içeriği uzantısıyla uyuşmuyor. Lütfen gerçek bir PDF, JPG veya PNG dosyası seçin.";
    }

    /// <summary>
    /// Yeni (düzeltme olmayan, kategorisiz) yüklemede seçilebilecek tür: yalnızca "Diğer" (8.6). Staj / Dilekçe / Ders
    /// muafiyeti eski belgelerde görünür ama yeni yüklemede kullanılmaz; yerine danışman kategori açar.
    /// </summary>
    public static string? ValidateNewUploadType(DocumentType type) => type switch
    {
        DocumentType.Other => null,
        DocumentType.Category => "Belgeyi yükleyeceğiniz kategoriyi seçin.",
        _ when !Enum.IsDefined(type) => "Geçerli bir belge türü seçin.",
        _ => "Bu belge türü artık kullanılmıyor. Danışmanınızın açtığı bir kategoriyi ya da \"Diğer\"i seçin."
    };

    /// <summary>Tür ve açıklama: "Diğer" seçilince danışman belgenin ne olduğunu anlayabilsin diye açıklama zorunludur.</summary>
    public static string? ValidateDetails(DocumentType type, string? description)
    {
        if (!Enum.IsDefined(type))
        {
            return "Geçerli bir belge türü seçin.";
        }
        var text = Normalize(description);
        if (type == DocumentType.Other && text is null)
        {
            return "\"Diğer\" türündeki belge için ne olduğunu açıklamaya yazın.";
        }
        return text is not null && text.Length > DescriptionMaxLength
            ? $"Açıklama en fazla {DescriptionMaxLength} karakter olabilir."
            : null;
    }

    /// <summary>
    /// Gösterilecek dosya adı: yol kısmı atılır (ör. "C:\fakepath\a.pdf" → "a.pdf"), kontrol karakterleri temizlenir,
    /// uzantı korunarak en fazla 200 karaktere kısaltılır. Bu ad diske yazılmaz; yalnızca indirmede verilir.
    /// </summary>
    public static string SafeDisplayName(string fileName)
    {
        var name = fileName.Replace('\\', '/');
        name = name[(name.LastIndexOf('/') + 1)..];
        name = new string(name.Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (name.Length == 0)
        {
            name = "belge";
        }
        if (name.Length > FileNameMaxLength)
        {
            var extension = Path.GetExtension(name);
            name = name[..(FileNameMaxLength - extension.Length)] + extension;
        }
        return name;
    }

    public static bool CanOpenNewPending(int pendingCount) => pendingCount < MaxPendingPerStudent;

    /// <summary>Yalnızca incelenmemiş belge incelenir (sonuç: incelendi veya düzeltme istendi).</summary>
    public static bool CanReview(DocumentStatus status) => status == DocumentStatus.Pending;

    /// <summary>İnceleme isteği: hedef durum incelendi / düzeltme istendi olmalı; düzeltme isteğinde not zorunlu.</summary>
    public static string? ValidateReview(DocumentStatus target, string? note)
    {
        if (target == DocumentStatus.Pending)
        {
            return "Belge \"incelendi\" veya \"düzeltme istendi\" olarak işaretlenebilir.";
        }
        var text = Normalize(note);
        if (target == DocumentStatus.CorrectionRequested && text is null)
        {
            return "Düzeltme isterken öğrenciye neyin düzeltilmesi gerektiğini yazın.";
        }
        return text is not null && text.Length > ReviewNoteMaxLength
            ? $"Not en fazla {ReviewNoteMaxLength} karakter olabilir."
            : null;
    }

    /// <summary>Öğrenci yalnızca kendi, henüz incelenmemiş belgesini silebilir (geri çekme).</summary>
    public static bool CanDelete(DocumentStatus status, bool isOwner) => isOwner && status == DocumentStatus.Pending;

    /// <summary>Düzeltilmiş sürüm yalnızca "düzeltme istendi" denen ve henüz yerine yenisi gönderilmemiş belgeye yüklenir.</summary>
    public static bool CanReplace(DocumentStatus status, bool hasReplacement) =>
        status == DocumentStatus.CorrectionRequested && !hasReplacement;

    public static EffectiveDocumentStatus EffectiveStatus(DocumentStatus status, bool hasReplacement) => status switch
    {
        DocumentStatus.CorrectionRequested when hasReplacement => EffectiveDocumentStatus.Replaced,
        DocumentStatus.Pending => EffectiveDocumentStatus.Pending,
        DocumentStatus.Reviewed => EffectiveDocumentStatus.Reviewed,
        DocumentStatus.CorrectionRequested => EffectiveDocumentStatus.CorrectionRequested,
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };

    public static string? Normalize(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
