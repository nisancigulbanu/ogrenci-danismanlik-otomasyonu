using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.AdvisorAssignments;

/// <summary>Atamalar ekranındaki hızlı filtreler.</summary>
public enum AssignmentState
{
    /// <summary>Tüm öğrenciler.</summary>
    All,

    /// <summary>Aktif danışmanı olmayanlar (OBİS'te danışmanı tanımlı değil, ör. yeni kayıt olanlar).</summary>
    Unassigned,

    /// <summary>Danışmanı OBİS'te pasife alınmış olanlar (OBİS'te yeni danışman atanmalı).</summary>
    InactiveAdvisor
}

/// <summary>Atamalar ekranı öğrenci listesi sorgu parametreleri.</summary>
public class AssignmentStudentQuery
{
    /// <summary>Ad, soyad veya öğrenci no içinde arar.</summary>
    public string? Search { get; set; }
    public int? ClassYear { get; set; }

    /// <summary>Yalnızca bu danışmana aktif olarak atanmış öğrenciler.</summary>
    public int? AdvisorId { get; set; }
    public AssignmentState State { get; set; } = AssignmentState.All;

    /// <summary>Mezun, ilişiği kesilmiş veya OBİS'te pasif öğrencileri de getirir (bunların aktif ataması yoktur).</summary>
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

/// <summary>Atamalar ekranı satırı: yalnızca temel öğrenci bilgisi ve aktif ataması.</summary>
public sealed record AssignmentStudentItem(
    int Id,
    string StudentNumber,
    string FirstName,
    string LastName,
    int ClassYear,
    StudentStatus Status,
    bool IsActive,
    CurrentAssignment? Assignment);

/// <summary>Bölümle kaydı süren öğrenciler üzerinden özet sayılar (filtrelerden bağımsız).</summary>
public sealed record AssignmentSummary(int TotalStudents, int Unassigned, int InactiveAdvisor);

public sealed record AssignmentStudentList(
    IReadOnlyList<AssignmentStudentItem> Items,
    int TotalCount,
    int Page,
    int PageSize,
    AssignmentSummary Summary);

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

    /// <summary>OBİS'te pasif danışmanları da getirir.</summary>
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
