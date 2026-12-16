using System.Linq.Expressions;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Students;

/// <summary>
/// Arşiv (Salı revizyonu, madde 2): bölümle kaydı biten öğrenci arşive düşer. Ayrı bir alan tutulmaz; durum OBİS'ten
/// gelen veriden hesaplanır (OBİS salt okunurdur): mezun, kaydı silinmiş, yatay geçişle ayrılmış ya da OBİS listesinden
/// kalkmış (IsActive = false). Aynı statüler OBİS senkronizasyonunda danışman atamasını da kapatır
/// (<see cref="AdvisorAssignments.AdvisorAssignmentRules.IsEnrolledStatus"/>).
/// </summary>
public static class StudentArchiveRules
{
    /// <summary>EF sorgusunda kullanılabilen arşiv koşulu.</summary>
    public static readonly Expression<Func<Student, bool>> IsArchived = s =>
        !s.IsActive
        || s.Status == StudentStatus.Graduated
        || s.Status == StudentStatus.Withdrawn
        || s.Status == StudentStatus.TransferredOut;

    /// <summary>Ana listedeki (arşivde olmayan) öğrenciler.</summary>
    public static readonly Expression<Func<Student, bool>> IsNotArchived = s =>
        s.IsActive
        && s.Status != StudentStatus.Graduated
        && s.Status != StudentStatus.Withdrawn
        && s.Status != StudentStatus.TransferredOut;

    private static readonly Func<Student, bool> IsArchivedCompiled = IsArchived.Compile();

    public static bool IsArchivedStudent(Student student) => IsArchivedCompiled(student);
}
