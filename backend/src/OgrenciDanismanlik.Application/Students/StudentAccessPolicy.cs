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
    /// <summary>Kullanıcının listede görebileceği öğrenciler.</summary>
    IQueryable<Student> VisibleStudents();

    /// <summary>Öğrenci detayına (akademik bilgiler, danışmanlık kayıtları) erişim kontrolü. Ret durumu audit log'a yazılır.</summary>
    Task<StudentAccessResult> CheckDetailAccessAsync(int studentId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Arşivdeki (mezun, kaydı silinmiş, yatay geçiş yapmış ya da OBİS'ten kalkmış) öğrenciler, salt okunur görünüm için:
    /// danışman yalnızca geçmişte danışmanı olduğu öğrencileri, bölüm başkanı kendi bölümünün tümünü görür.
    /// </summary>
    IQueryable<Student> ArchivedStudents();

    /// <summary>Arşivdeki öğrencinin salt okunur kaydına erişim kontrolü. Ret durumu audit log'a yazılır.</summary>
    Task<StudentAccessResult> CheckArchiveAccessAsync(int studentId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Erişim kuralları:
/// - Öğrenci: yalnızca kendisi (liste + detay)
/// - Danışman: kendisine AKTİF olarak atanmış öğrenciler (liste + detay); danışman değişince erişim yeni danışmana geçer
/// - Bölüm yetkilisi (bölüm başkanı): kendi bölümünün tüm öğrencileri (liste + detay); danışmanın gördüğü her şeyi
///   salt okunur görür (detay, görüşme notları, danışman geçmişi, uyarılar, randevular, belgeler). Yazma işlemleri danışmandadır.
///   Bölüm başkanı "danışman" görünümüne geçtiğinde yalnızca kendi aktif öğrencilerini görür (token'da tek aktif rol).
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
        var studentDepartmentId = await db.Students
            .Where(s => s.Id == studentId)
            .Select(s => (int?)s.DepartmentId)
            .SingleOrDefaultAsync(cancellationToken);
        if (studentDepartmentId is null)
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
        else if (currentUser.IsInRole(Roles.DepartmentAdmin) && currentUser.DepartmentId is { } departmentId)
        {
            // Bölüm başkanı, danışmanların gördüğü her şeyi görür; ama yalnızca kendi bölümünde
            allowed = studentDepartmentId == departmentId;
        }

        if (!allowed)
        {
            await audit.LogAsync(AuditActions.StudentAccessDenied, currentUser.UserId,
                entityType: nameof(Student), entityId: studentId.ToString(), cancellationToken: cancellationToken);
            return StudentAccessResult.Forbidden;
        }
        return StudentAccessResult.Allowed;
    }

    public IQueryable<Student> ArchivedStudents()
    {
        var archived = db.Students.Where(StudentArchiveRules.IsArchived);
        if (currentUser.IsInRole(Roles.Advisor) && currentUser.AdvisorId is { } advisorId)
        {
            return archived.Where(s => s.AdvisorAssignments.Any(a => a.AdvisorId == advisorId));
        }
        if (currentUser.IsInRole(Roles.DepartmentAdmin) && currentUser.DepartmentId is { } departmentId)
        {
            return archived.Where(s => s.DepartmentId == departmentId);
        }
        return db.Students.Where(_ => false);
    }

    public async Task<StudentAccessResult> CheckArchiveAccessAsync(int studentId, CancellationToken cancellationToken = default)
    {
        if (!await db.Students.AnyAsync(s => s.Id == studentId, cancellationToken))
        {
            return StudentAccessResult.NotFound;
        }
        if (await ArchivedStudents().AnyAsync(s => s.Id == studentId, cancellationToken))
        {
            return StudentAccessResult.Allowed;
        }
        await audit.LogAsync(AuditActions.StudentAccessDenied, currentUser.UserId,
            entityType: nameof(Student), entityId: studentId.ToString(), cancellationToken: cancellationToken);
        return StudentAccessResult.Forbidden;
    }
}
