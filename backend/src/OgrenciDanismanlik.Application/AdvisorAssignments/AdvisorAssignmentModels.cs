using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.AdvisorAssignments;

/// <summary>Atama ekranındaki hızlı filtreler.</summary>
public enum AssignmentState
{
    /// <summary>Tüm öğrenciler.</summary>
    All,

    /// <summary>Aktif danışmanı olmayanlar (ör. yeni kayıt olanlar).</summary>
    Unassigned,

    /// <summary>Danışmanı OBİS'te pasife alınmış olanlar (yeniden atanmalı).</summary>
    InactiveAdvisor,

    /// <summary>Sistemdeki danışmanı OBİS'tekinden farklı olanlar (elle yapılan atama korunmuştur).</summary>
    ObisMismatch
}

/// <summary>Atama ekranı öğrenci listesi sorgu parametreleri.</summary>
public class AssignmentStudentQuery
{
    /// <summary>Ad, soyad veya öğrenci no içinde arar.</summary>
    public string? Search { get; set; }
    public int? ClassYear { get; set; }

    /// <summary>Yalnızca bu danışmana aktif olarak atanmış öğrenciler.</summary>
    public int? AdvisorId { get; set; }
    public AssignmentState State { get; set; } = AssignmentState.All;

    /// <summary>Mezun, ilişiği kesilmiş veya OBİS'te pasif öğrencileri de getirir (bunlara atama yapılamaz).</summary>
    public bool IncludeInactive { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

/// <summary>Öğrencinin aktif ataması.</summary>
public sealed record CurrentAssignment(
    int AssignmentId,
    int AdvisorId,
    string AdvisorName,
    bool AdvisorIsActive,
    DateOnly StartDate,
    AssignmentSource Source);

/// <summary>
/// Atama ekranı satırı: yalnızca temel öğrenci bilgisi (bölüm yetkilisi GANO ve ders bilgisi görmez).
/// ObisAdvisorName yalnızca sistemdeki danışman OBİS'tekinden farklıysa doludur.
/// CanAssign: öğrenciye atama yapılabilir mi (sunucu karar verir, arayüz yalnızca seçimi kapatır).
/// </summary>
public sealed record AssignmentStudentItem(
    int Id,
    string StudentNumber,
    string FirstName,
    string LastName,
    int ClassYear,
    StudentStatus Status,
    bool IsActive,
    CurrentAssignment? Assignment,
    string? ObisAdvisorName,
    bool CanAssign);

/// <summary>Bölümün atanabilir öğrencileri üzerinden özet sayılar (filtrelerden bağımsız).</summary>
public sealed record AssignmentSummary(int TotalStudents, int Unassigned, int InactiveAdvisor, int ObisMismatch);

public sealed record AssignmentStudentList(
    IReadOnlyList<AssignmentStudentItem> Items,
    int TotalCount,
    int Page,
    int PageSize,
    AssignmentSummary Summary);

/// <summary>Tekli ve toplu atama isteği: seçilen öğrencilerin hepsi aynı danışmana atanır.</summary>
public sealed record AssignAdvisorRequest(IReadOnlyList<int> StudentIds, int AdvisorId, string? Note);

/// <summary>Assigned: yeni atanan veya danışmanı değişen; Unchanged: zaten bu danışmanda olan öğrenci sayısı.</summary>
public sealed record AssignAdvisorResult(int Assigned, int Unchanged);

/// <summary>Atama geçmişinin bir satırı (en yeni önce).</summary>
public sealed record AssignmentHistoryItem(
    int Id,
    int AdvisorId,
    string AdvisorName,
    DateOnly StartDate,
    DateOnly? EndDate,
    AssignmentSource Source,
    string? Note,
    bool IsActive);

public sealed record AssignmentHistory(
    int StudentId,
    string StudentNumber,
    string FullName,
    IReadOnlyList<AssignmentHistoryItem> Items);

/// <summary>Danışman listesi sorgu parametreleri.</summary>
public class AdvisorListQuery
{
    /// <summary>Ad, soyad veya sicil kodu içinde arar.</summary>
    public string? Search { get; set; }

    /// <summary>OBİS'te pasif danışmanları da getirir (bunlara atama yapılamaz).</summary>
    public bool IncludeInactive { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;
}

/// <summary>Danışman ve aktif öğrenci sayısı (rapor Senaryo 5, adım 3).</summary>
public sealed record AdvisorListItem(
    int Id,
    string StaffCode,
    string Title,
    string FirstName,
    string LastName,
    string Email,
    bool IsActive,
    int ActiveStudentCount);
