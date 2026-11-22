using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Obis;

public sealed record SyncStatus(
    bool IsRunning, DateTime? LastSucceededAt, DateTime? LastFinishedAt, bool? LastSucceeded,
    bool ScheduleEnabled, DateTime? NextScheduledAt, string Source);

public sealed record SyncRunItem(
    int Id, DateTime StartedAt, DateTime FinishedAt, SyncTrigger Trigger, bool Succeeded,
    int Inserted, int Updated, int Deactivated, string? ErrorMessage);

/// <summary>Sistem yöneticisinin senkronizasyon ekranı (rapor Bölüm 4: veri senkronizasyonu yönetimi). Öğrenci verisi dönmez.</summary>
public interface ISyncAdminService
{
    Task<ServiceResult<SyncStatus>> GetStatusAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<PagedResult<SyncRunItem>>> GetRunsAsync(int page, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>"Şimdi çalıştır": arka planda başlar; zaten çalışıyorsa Conflict.</summary>
    Task<ServiceResult<SyncStatus>> TriggerAsync(CancellationToken cancellationToken = default);
}

public class SyncAdminService(IApplicationDbContext db, ISyncRunner runner, ICurrentUser currentUser, IAuditLogger audit)
    : ISyncAdminService
{
    private const int MaxPageSize = 50;

    public async Task<ServiceResult<SyncStatus>> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        if (!IsSystemAdmin())
        {
            return Forbidden<SyncStatus>();
        }
        var runs = db.SyncRuns.AsNoTracking();
        var lastSucceeded = await runs.Where(r => r.Succeeded).MaxAsync(r => (DateTime?)r.FinishedAt, cancellationToken);
        var last = await runs.OrderByDescending(r => r.FinishedAt).ThenByDescending(r => r.Id)
            .Select(r => new { r.FinishedAt, r.Succeeded }).FirstOrDefaultAsync(cancellationToken);
        return ServiceResult<SyncStatus>.Ok(new SyncStatus(
            runner.IsRunning, lastSucceeded, last?.FinishedAt, last?.Succeeded,
            runner.ScheduleEnabled, runner.NextScheduledRunUtc, runner.Source));
    }

    public async Task<ServiceResult<PagedResult<SyncRunItem>>> GetRunsAsync(int page, int pageSize, CancellationToken cancellationToken = default)
    {
        if (!IsSystemAdmin())
        {
            return Forbidden<PagedResult<SyncRunItem>>();
        }
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        var query = db.SyncRuns.AsNoTracking();
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(r => r.StartedAt).ThenByDescending(r => r.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(r => new SyncRunItem(r.Id, r.StartedAt, r.FinishedAt, r.Trigger, r.Succeeded,
                r.Inserted, r.Updated, r.Deactivated, r.ErrorMessage))
            .ToListAsync(cancellationToken);
        return ServiceResult<PagedResult<SyncRunItem>>.Ok(new PagedResult<SyncRunItem>(items, total, page, pageSize));
    }

    public async Task<ServiceResult<SyncStatus>> TriggerAsync(CancellationToken cancellationToken = default)
    {
        if (!IsSystemAdmin())
        {
            return Forbidden<SyncStatus>();
        }
        if (!runner.TryStart(SyncTrigger.Manual, currentUser.UserId))
        {
            return ServiceResult<SyncStatus>.Fail(ServiceError.Conflict, "Senkronizasyon şu anda çalışıyor. Bitince yeniden deneyin.");
        }
        await audit.LogAsync(AuditActions.SyncTriggered, currentUser.UserId, cancellationToken: cancellationToken);
        return await GetStatusAsync(cancellationToken);
    }

    private bool IsSystemAdmin() => currentUser.IsInRole(Roles.SystemAdmin);

    private static ServiceResult<T> Forbidden<T>() =>
        ServiceResult<T>.Fail(ServiceError.Forbidden, "Senkronizasyon ekranı yalnızca sistem yöneticisine açıktır.");
}
