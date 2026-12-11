using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Documents;

/// <summary>Kategorinin bugüne göre durumu: henüz açılmadı, açık, kapandı (son gün geçti ya da danışman kapattı).</summary>
public enum DocumentCategoryState
{
    Upcoming,
    Open,
    Closed
}

/// <summary>Öğrencinin bir kategorideki durumu: en son yüklediği (yerine yenisi gönderilmemiş) belgenin durumu.</summary>
public enum CategorySubmissionStatus
{
    NotSubmitted,
    Pending,
    Reviewed,
    CorrectionRequested
}

/// <summary>
/// Danışmanın kategori listesindeki satır. SubmittedCount: en az bir belge yüklemiş seçili öğrenci sayısı;
/// PendingCount: incelenmeyi bekleyen belge sayısı. CanEdit / CanClose / CanDelete sunucuda hesaplanır.
/// </summary>
public sealed record DocumentCategoryItem(
    int Id,
    string Name,
    string? Description,
    DateOnly OpensOn,
    DateOnly ClosesOn,
    DateTime? ClosedAt,
    DocumentCategoryState State,
    int StudentCount,
    int SubmittedCount,
    int PendingCount,
    int DocumentCount,
    bool CanEdit,
    bool CanClose,
    bool CanDelete,
    bool IsArchived = false,
    bool CanArchive = false);

/// <summary>Kategorideki öğrenci ve kategoriye gönderdiği belgenin durumu.</summary>
public sealed record DocumentCategoryStudentItem(
    int StudentId,
    string StudentNumber,
    string FirstName,
    string LastName,
    int ClassYear,
    CategorySubmissionStatus Status,
    DateTime? LastUploadedAt,
    bool IsActiveAdvisee);

/// <summary>Kategori ayrıntısı: kim yükledi, kim yüklemedi (danışman).</summary>
public sealed record DocumentCategoryDetail(DocumentCategoryItem Category, IReadOnlyList<DocumentCategoryStudentItem> Students);

/// <summary>Kategori oluşturma / düzenleme. StudentIds: kategorinin açılacağı öğrenciler (danışmanın aktif öğrencileri).</summary>
public sealed record DocumentCategoryRequest(
    string? Name,
    string? Description,
    DateOnly OpensOn,
    DateOnly ClosesOn,
    IReadOnlyList<int>? StudentIds);

/// <summary>Öğrencinin gördüğü, danışmanının açtığı kategori (açık ya da yakında açılacak) ve kendi durumu.</summary>
public sealed record StudentDocumentCategory(
    int Id,
    string Name,
    string? Description,
    DateOnly OpensOn,
    DateOnly ClosesOn,
    DocumentCategoryState State,
    CategorySubmissionStatus Status,
    bool CanUpload);

/// <summary>Arşivde seçilebilecek dönem (içinde arşivlenmiş belge olan geçmiş dönemler, yeniden eskiye).</summary>
public sealed record DocumentArchiveTerm(string AcademicYear, TermSeason Season, string Label);
