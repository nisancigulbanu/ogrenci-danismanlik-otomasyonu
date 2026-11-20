using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Documents;

/// <summary>Belge satırı. Can* bayrakları sunucuda hesaplanır; arayüz yalnızca düğmeleri gösterir/gizler.</summary>
public sealed record DocumentItem(
    int Id,
    int StudentId,
    string StudentNumber,
    string StudentFirstName,
    string StudentLastName,
    DocumentType Type,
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
    bool CanReplace);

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

public sealed record ReviewDocumentRequest(DocumentStatus Status, string? Note);

/// <summary>Yüklenen dosya (ASP.NET'ten bağımsız). Content baştan okunabilir (seek edilebilir) olmalıdır.</summary>
public sealed record DocumentUpload(string FileName, long Length, Stream Content);

public sealed record DocumentUploadRequest(DocumentType Type, string? Description, int? ReplacesDocumentId);

/// <summary>İndirilecek dosya.</summary>
public sealed record DocumentFile(Stream Content, string ContentType, string FileName);
