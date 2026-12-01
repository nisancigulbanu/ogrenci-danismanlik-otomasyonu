using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Alerts;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Application.Settings;

/// <summary>Bölüm ayarları. IsDefault: bölüm henüz ayar kaydetmedi, varsayılanlar geçerli.</summary>
public sealed record DepartmentSettingsDto(decimal GpaThreshold, int GraduationEcts, bool IsDefault, DateTime? UpdatedAt);

public sealed record DepartmentSettingsRequest(decimal GpaThreshold, int GraduationEcts);

/// <summary>Kaydedilen ayarlar ve hemen ardından yapılan uyarı değerlendirmesinin özeti.</summary>
public sealed record DepartmentSettingsUpdateResult(DepartmentSettingsDto Settings, AlertEvaluationResult Evaluation);

public interface IDepartmentSettingsService
{
    Task<ServiceResult<DepartmentSettingsDto>> GetAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<DepartmentSettingsUpdateResult>> UpdateAsync(DepartmentSettingsRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// Bölüm ayarlarını yalnızca bölüm yetkilisi, yalnızca kendi bölümü için görür ve değiştirir.
/// GANO eşiği değişince bölümün uyarıları hemen yeniden değerlendirilir.
/// </summary>
public class DepartmentSettingsService(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IAlertEvaluator evaluator,
    TimeProvider time) : IDepartmentSettingsService
{
    public async Task<ServiceResult<DepartmentSettingsDto>> GetAsync(CancellationToken cancellationToken = default)
    {
        if (DepartmentId() is not { } departmentId)
        {
            return Forbidden<DepartmentSettingsDto>();
        }
        var entity = await db.DepartmentSettings.AsNoTracking()
            .SingleOrDefaultAsync(s => s.DepartmentId == departmentId, cancellationToken);
        return ServiceResult<DepartmentSettingsDto>.Ok(ToDto(entity));
    }

    public async Task<ServiceResult<DepartmentSettingsUpdateResult>> UpdateAsync(
        DepartmentSettingsRequest request, CancellationToken cancellationToken = default)
    {
        if (DepartmentId() is not { } departmentId)
        {
            return Forbidden<DepartmentSettingsUpdateResult>();
        }
        var values = new DepartmentSettingsValues(request.GpaThreshold, request.GraduationEcts);
        if (DepartmentSettingsRules.Validate(values) is { } error)
        {
            return ServiceResult<DepartmentSettingsUpdateResult>.Fail(ServiceError.Validation, error);
        }

        var entity = await db.DepartmentSettings.SingleOrDefaultAsync(s => s.DepartmentId == departmentId, cancellationToken);
        if (entity is null)
        {
            entity = new DepartmentSettings { DepartmentId = departmentId };
            db.DepartmentSettings.Add(entity);
        }
        entity.GpaThreshold = values.GpaThreshold;
        entity.GraduationEcts = values.GraduationEcts;
        entity.UpdatedAt = time.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(cancellationToken);   // değişiklik audit log'a yazılır (IAuditedEntity)

        // Yeni eşik hemen geçerli olsun: yalnızca bu bölüm yeniden değerlendirilir
        var evaluation = await evaluator.EvaluateAsync(departmentId, notify: true, cancellationToken);
        return ServiceResult<DepartmentSettingsUpdateResult>.Ok(new DepartmentSettingsUpdateResult(ToDto(entity), evaluation));
    }

    private static DepartmentSettingsDto ToDto(DepartmentSettings? entity) =>
        entity is null
            ? new DepartmentSettingsDto(DepartmentSettingsRules.Defaults.GpaThreshold, DepartmentSettingsRules.Defaults.GraduationEcts,
                IsDefault: true, UpdatedAt: null)
            : new DepartmentSettingsDto(entity.GpaThreshold, entity.GraduationEcts, IsDefault: false, entity.UpdatedAt);

    private int? DepartmentId() => currentUser.IsInRole(Roles.DepartmentAdmin) ? currentUser.DepartmentId : null;

    private static ServiceResult<T> Forbidden<T>() =>
        ServiceResult<T>.Fail(ServiceError.Forbidden, "Bölüm ayarlarını yalnızca bölüm yetkilisi değiştirebilir.");
}
