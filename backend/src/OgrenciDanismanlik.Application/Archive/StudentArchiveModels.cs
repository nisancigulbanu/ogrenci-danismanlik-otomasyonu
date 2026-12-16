using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Archive;

/// <summary>Arşiv listesi sorgusu: arama (numara veya ad), OBİS durumu ve sayfalama.</summary>
public sealed class ArchivedStudentQuery
{
    public string? Search { get; set; }
    public StudentStatus? Status { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

/// <summary>
/// Arşiv listesindeki öğrenci (Salı revizyonu, madde 2). Status OBİS'teki son durumdur; OBİS'ten kalkmış öğrencide
/// RemovedFromObis true olur. LeftOn: danışmanlığın bittiği gün (danışman için kendi atamasının, bölüm başkanı için
/// son atamanın bitişi).
/// </summary>
public sealed record ArchivedStudentItem(
    int Id,
    string StudentNumber,
    string FullName,
    StudentStatus Status,
    bool RemovedFromObis,
    int ClassYear,
    decimal? Gpa,
    string? LastAdvisorName,
    DateOnly? LeftOn);

/// <summary>Arşivdeki öğrencinin danışmanlık dönemi.</summary>
public sealed record ArchivedAssignmentItem(string AdvisorName, DateOnly StartDate, DateOnly? EndDate);

/// <summary>Arşivdeki görüşme notu (salt okunur).</summary>
public sealed record ArchivedMeetingNoteItem(
    int Id,
    DateOnly MeetingDate,
    MeetingType MeetingType,
    MeetingTopic Topic,
    string? TopicTitle,
    string Summary,
    string? Decision,
    string? NextStep,
    string Author);

/// <summary>Arşivdeki belge (dosyası yetkili uçtan indirilir).</summary>
public sealed record ArchivedDocumentItem(
    int Id,
    DocumentType Type,
    string? CategoryName,
    string OriginalFileName,
    long SizeBytes,
    DocumentStatus Status,
    DateTime UploadedAt);

/// <summary>
/// Arşivdeki öğrencinin salt okunur kaydı. En az yetki: danışman yalnızca kendi yazdığı görüşme notlarını görür
/// (öğrencinin sonraki danışmanının notları değil); bölüm başkanı tüm notları görür (OwnNotesOnly false).
/// </summary>
public sealed record ArchivedStudentDetail(
    ArchivedStudentItem Student,
    string DepartmentName,
    string Email,
    DateOnly EnrolledOn,
    int TotalEcts,
    bool OwnNotesOnly,
    IReadOnlyList<ArchivedAssignmentItem> Assignments,
    IReadOnlyList<ArchivedMeetingNoteItem> MeetingNotes,
    IReadOnlyList<ArchivedDocumentItem> Documents);

/// <summary>İndirilecek belge dosyası.</summary>
public sealed record ArchivedDocumentFile(Stream Content, string ContentType, string FileName);
