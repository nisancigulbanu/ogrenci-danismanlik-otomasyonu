using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Documents;

/// <summary>
/// Belge satırı. Can* bayrakları sunucuda hesaplanır; arayüz yalnızca düğmeleri gösterir/gizler. Kategoriye yüklenen
/// belgede (Type = Category) kategori adı gelir. IsArchived: geçmiş döneme ait ve işi bitmiş belge (8.6, salt okunur).
/// </summary>
public sealed record DocumentItem(
    int Id,
    int StudentId,
    string StudentNumber,
    string StudentFirstName,
    string StudentLastName,
    DocumentType Type,
    int? DocumentCategoryId,
    string? CategoryName,
    string? Description,
    string FileName,
    string ContentType,
    long SizeBytes,
    DateTime UploadedAt,
    DocumentStatus Status,
    EffectiveDocumentStatus EffectiveStatus,
    string? ReviewNote,
    string? ReviewedByName,
    DateTime? ReviewedAt,
    int? ReplacesDocumentId,
    string? ReplacesFileName,
    int? ReplacedByDocumentId,
    bool CanReview,
    bool CanDelete,
    bool CanReplace,
    bool IsArchived);

/// <summary>Sayfalı belge listesi. CanUpload ve bekleyen sayısı öğrencinin yükleme formu içindir.</summary>
public sealed record DocumentList(
    IReadOnlyList<DocumentItem> Items,
    int TotalCount,
    int Page,
    int PageSize,
    bool CanUpload,
    int PendingCount,
    int MaxPending);

public enum DocumentView
{
    /// <summary>Tümü, en yeni önce.</summary>
    All,

    /// <summary>İncelenmeyi bekleyenler, en eskisi önce.</summary>
    Pending,

    /// <summary>İncelenmiş olanlar (incelendi + düzeltme istendi), en yeni önce.</summary>
    Reviewed
}

/// <summary>
/// Dönem sonu arşivi (8.6). Current: bu dönemin belgeleri ve işi bitmemiş (bekleyen, düzeltme beklenen) eski belgeler;
/// Archive: geçmiş dönemlerin işi bitmiş belgeleri (dönem verilirse yalnızca o dönem); All: hepsi (öğrenci detayı).
/// </summary>
public enum DocumentScope
{
    All,
    Current,
    Archive
}

/// <summary>Liste süzgeçleri: kapsam (dönem / arşiv), kategori ya da tür (ör. "Diğer", eski türler).</summary>
public sealed record DocumentListFilter(
    DocumentScope Scope = DocumentScope.All,
    int? CategoryId = null,
    DocumentType? Type = null,
    string? AcademicYear = null,
    TermSeason? Season = null);

public sealed record ReviewDocumentRequest(DocumentStatus Status, string? Note);

/// <summary>Yüklenen dosya (ASP.NET'ten bağımsız). Content baştan okunabilir (seek edilebilir) olmalıdır.</summary>
public sealed record DocumentUpload(string FileName, long Length, Stream Content);

/// <summary>
/// Yükleme isteği. CategoryId verilirse belge o kategoriye yüklenir (Type yok sayılır); verilmezse yalnızca "Diğer"
/// seçilebilir. Düzeltilmiş sürümde tür ve kategori önceki belgeden alınır.
/// </summary>
public sealed record DocumentUploadRequest(DocumentType Type, string? Description, int? ReplacesDocumentId, int? CategoryId = null);

/// <summary>İndirilecek dosya.</summary>
public sealed record DocumentFile(Stream Content, string ContentType, string FileName);
