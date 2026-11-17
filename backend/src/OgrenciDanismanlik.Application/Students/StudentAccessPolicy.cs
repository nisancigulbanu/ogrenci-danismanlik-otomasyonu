using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Application.Students;

public enum StudentAccessResult
{
    Allowed,
    NotFound,
    Forbidden
}

/// <summary>Kimin hangi öğrenciyi görebileceği (en az yetki ilkesi). Öğrenci verisi sunan her servis bunu kullanmalıdır.</summary>
public interface IStudentAccessPolicy
{
    /// <summary>Kullanıcının listede görebileceği öğrenciler. Bölüm yetkilisi için yalnızca temel bilgiler gösterilmelidir.</summary>
    IQueryable<Student> VisibleStudents();

    /// <summary>Öğrenci detayına (akademik bilgiler, danışmanlık kayıtları) erişim kontrolü. Ret durumu audit log'a yazılır.</summary>
    Task<StudentAccessResult> CheckDetailAccessAsync(int studentId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Erişim kuralları:
/// - Öğrenci: yalnızca kendisi (liste + detay)
/// - Danışman: kendisine AKTİF olarak atanmış öğrenciler (liste + detay); danışman değişince erişim yeni danışmana geçer
/// - Bölüm yetkilisi: kendi bölümünün öğrencileri, yalnızca temel liste; detay yok
/// - Sistem yöneticisi: öğrenci verisi yok
/// </summary>
public class StudentAccessPolicy(IApplicationDbContext db, ICurrentUser currentUser, IAuditLogger audit) : IStudentAccessPolicy
{
    public IQueryable<Student> VisibleStudents()
    {
        if (currentUser.IsInRole(Roles.Student) && currentUser.StudentId is { } studentId)
        {
            return db.Students.Where(s => s.Id == studentId);
        }
        if (currentUser.IsInRole(Roles.Advisor) && currentUser.AdvisorId is { } advisorId)
        {
            return db.Students.Where(s => s.AdvisorAssignments.Any(a => a.AdvisorId == advisorId && a.EndDate == null));
        }
        if (currentUser.IsInRole(Roles.DepartmentAdmin) && currentUser.DepartmentId is { } departmentId)
        {
            return db.Students.Where(s => s.DepartmentId == departmentId);
        }
        return db.Students.Where(_ => false);
    }

    public async Task<StudentAccessResult> CheckDetailAccessAsync(int studentId, CancellationToken cancellationToken = default)
    {
        if (!await db.Students.AnyAsync(s => s.Id == studentId, cancellationToken))
        {
            return StudentAccessResult.NotFound;
        }

        var allowed = false;
        if (currentUser.IsInRole(Roles.Student))
        {
            allowed = currentUser.StudentId == studentId;
        }
        else if (currentUser.IsInRole(Roles.Advisor) && currentUser.AdvisorId is { } advisorId)
        {
            allowed = await db.AdvisorAssignments.AnyAsync(
                a => a.StudentId == studentId && a.AdvisorId == advisorId && a.EndDate == null, cancellationToken);
        }

        if (!allowed)
        {
            await audit.LogAsync(AuditActions.StudentAccessDenied, currentUser.UserId,
                entityType: nameof(Student), entityId: studentId.ToString(), cancellationToken: cancellationToken);
            return StudentAccessResult.Forbidden;
        }
        return StudentAccessResult.Allowed;
    }
}
