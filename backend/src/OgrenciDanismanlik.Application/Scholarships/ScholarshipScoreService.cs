using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Application.Scholarships;

/// <summary>Ayarlar ve son değiştirilme zamanı (kayıt yoksa varsayılanlar, UpdatedAt boş).</summary>
public sealed record ScholarshipScoringSettingsResponse(ScholarshipScoringConfig Settings, DateTime? UpdatedAt);

public interface IScholarshipScoreService
{
    Task<ServiceResult<ScholarshipScoringSettingsResponse>> GetSettingsAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<ScholarshipScoringSettingsResponse>> UpdateSettingsAsync(ScholarshipScoringConfig settings, CancellationToken cancellationToken = default);
    Task<ServiceResult<ScholarshipScore>> GetScoreAsync(int studentId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Burs puanlaması (5.7). Puan saklanmaz; her istekte formdan, burs satırlarından, OBİS verisinden ve öğrencinin
/// bölümünün ayarlarından hesaplanır (ayar değişince puan hemen güncel olur).
/// - Puanı öğrencinin aktif danışmanı ve bölüm yetkilisi görür; öğrenci kendi puanını görmez (kullanıcı kararı).
/// - Ayarları yalnızca bölüm yetkilisi, kendi bölümü için değiştirir.
/// </summary>
public class ScholarshipScoreService(
    IApplicationDbContext db,
    IStudentAccessPolicy accessPolicy,
    ICurrentUser currentUser,
    IAuditLogger audit,
    IAppClock clock) : IScholarshipScoreService
{
    public async Task<ServiceResult<ScholarshipScoringSettingsResponse>> GetSettingsAsync(CancellationToken cancellationToken = default)
    {
        if (AdminDepartmentId() is not { } departmentId)
        {
            return Forbidden<ScholarshipScoringSettingsResponse>();
        }
        var entity = await db.ScholarshipScoringSettings.AsNoTracking().SingleOrDefaultAsync(s => s.DepartmentId == departmentId, cancellationToken);
        return ServiceResult<ScholarshipScoringSettingsResponse>.Ok(ToResponse(entity));
    }

    public async Task<ServiceResult<ScholarshipScoringSettingsResponse>> UpdateSettingsAsync(
        ScholarshipScoringConfig settings, CancellationToken cancellationToken = default)
    {
        if (AdminDepartmentId() is not { } departmentId)
        {
            return Forbidden<ScholarshipScoringSettingsResponse>();
        }
        var errors = ScholarshipScoringRules.Validate(settings);
        if (errors.Count > 0)
        {
            return ServiceResult<ScholarshipScoringSettingsResponse>.Invalid("Ayarlarda düzeltilmesi gereken alanlar var.", errors);
        }

        var entity = await db.ScholarshipScoringSettings.SingleOrDefaultAsync(s => s.DepartmentId == departmentId, cancellationToken);
        if (entity is null)
        {
            entity = new ScholarshipScoringSettings { DepartmentId = departmentId };
            db.ScholarshipScoringSettings.Add(entity);
        }
        ScholarshipScoringSettingsMap.Apply(entity, settings);
        entity.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);   // değişiklik audit log'a yazılır (IAuditedEntity)
        return ServiceResult<ScholarshipScoringSettingsResponse>.Ok(ToResponse(entity));
    }

    public async Task<ServiceResult<ScholarshipScore>> GetScoreAsync(int studentId, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsInRole(Roles.Advisor) && !currentUser.IsInRole(Roles.DepartmentAdmin))
        {
            return ServiceResult<ScholarshipScore>.Fail(ServiceError.Forbidden, "Burs puanını yalnızca öğrencinin danışmanı ve bölüm yetkilisi görebilir.");
        }
        switch (await accessPolicy.CheckDetailAccessAsync(studentId, cancellationToken))
        {
            case StudentAccessResult.NotFound:
                return ServiceResult<ScholarshipScore>.Fail(ServiceError.NotFound, "Öğrenci bulunamadı.");
            case StudentAccessResult.Forbidden:
                return ServiceResult<ScholarshipScore>.Fail(ServiceError.Forbidden, "Bu öğrencinin bilgilerini görme yetkiniz yok.");
        }

        var student = await db.Students.AsNoTracking()
            .Where(s => s.Id == studentId)
            .Select(s => new { s.DepartmentId, s.ClassYear, s.Gpa, s.HasDisciplinaryPenalty, s.ExceedsNormalDuration })
            .SingleAsync(cancellationToken);
        var form = await db.StudentInfoForms.AsNoTracking().SingleOrDefaultAsync(f => f.StudentId == studentId, cancellationToken);
        var scholarships = await db.StudentScholarships.AsNoTracking().Where(s => s.StudentId == studentId).ToListAsync(cancellationToken);
        var settings = await db.ScholarshipScoringSettings.AsNoTracking()
            .SingleOrDefaultAsync(s => s.DepartmentId == student.DepartmentId, cancellationToken);
        var config = settings is null ? ScholarshipScoringConfig.Defaults : ScholarshipScoringSettingsMap.ToConfig(settings);

        var score = ScholarshipScoring.Calculate(config, new ScoringInput(
            studentId, student.ClassYear, student.Gpa, student.HasDisciplinaryPenalty, student.ExceedsNormalDuration, form, scholarships));

        await audit.LogAsync(AuditActions.StudentViewed, currentUser.UserId, nameof(Student), studentId.ToString(),
            details: "Burs puanı", cancellationToken: cancellationToken);
        return ServiceResult<ScholarshipScore>.Ok(score);
    }

    private int? AdminDepartmentId() =>
        currentUser.IsInRole(Roles.DepartmentAdmin) ? currentUser.DepartmentId : null;

    private static ScholarshipScoringSettingsResponse ToResponse(ScholarshipScoringSettings? entity) =>
        entity is null
            ? new ScholarshipScoringSettingsResponse(ScholarshipScoringConfig.Defaults, null)
            : new ScholarshipScoringSettingsResponse(ScholarshipScoringSettingsMap.ToConfig(entity), entity.UpdatedAt);

    private static ServiceResult<T> Forbidden<T>() =>
        ServiceResult<T>.Fail(ServiceError.Forbidden, "Burs puanlama ayarlarını yalnızca bölüm yetkilisi değiştirebilir.");
}
