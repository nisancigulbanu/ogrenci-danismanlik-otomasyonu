using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Application.Appointments;

public interface IAvailabilityService
{
    Task<ServiceResult<AvailabilityResponse>> GetMineAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<AvailabilityResponse>> ReplaceMineAsync(AvailabilityRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// Danışmanın haftalık müsaitliği (rapor F9). Yalnızca danışman kendi müsaitliğini görür ve değiştirir.
/// Değişiklik mevcut randevuları etkilemez; yalnızca bundan sonraki talepler yeni dilimlerden yapılır.
/// </summary>
public class AvailabilityService(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IOptions<AppointmentOptions> options) : IAvailabilityService
{
    public async Task<ServiceResult<AvailabilityResponse>> GetMineAsync(CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsInRole(Roles.Advisor) || currentUser.AdvisorId is not { } advisorId)
        {
            return Forbidden();
        }
        return ServiceResult<AvailabilityResponse>.Ok(await LoadAsync(advisorId, cancellationToken));
    }

    public async Task<ServiceResult<AvailabilityResponse>> ReplaceMineAsync(
        AvailabilityRequest request, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsInRole(Roles.Advisor) || currentUser.AdvisorId is not { } advisorId)
        {
            return Forbidden();
        }
        var windows = request.Windows ?? [];
        if (AppointmentRules.ValidateAvailability(windows, options.Value.SlotMinutes) is { } error)
        {
            return ServiceResult<AvailabilityResponse>.Fail(ServiceError.Validation, error);
        }

        // Aynı aralıklar yeniden gönderildiyse dokunulmaz; böylece audit log'a gereksiz silme/ekleme yazılmaz
        var existing = await db.AdvisorAvailabilities.Where(a => a.AdvisorId == advisorId).ToListAsync(cancellationToken);
        var incoming = windows.Distinct().ToHashSet();
        db.AdvisorAvailabilities.RemoveRange(existing.Where(e => !incoming.Contains(ToWindow(e))));
        var kept = existing.Select(ToWindow).ToHashSet();
        db.AdvisorAvailabilities.AddRange(incoming.Where(w => !kept.Contains(w)).Select(w => new AdvisorAvailability
        {
            AdvisorId = advisorId,
            DayOfWeek = w.DayOfWeek,
            StartTime = w.StartTime,
            EndTime = w.EndTime
        }));
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<AvailabilityResponse>.Ok(await LoadAsync(advisorId, cancellationToken));
    }

    private async Task<AvailabilityResponse> LoadAsync(int advisorId, CancellationToken cancellationToken)
    {
        var windows = await LoadWindowsAsync(db, advisorId, cancellationToken);
        return new AvailabilityResponse(options.Value.SlotMinutes, options.Value.BookingHorizonDays, windows);
    }

    /// <summary>Danışmanın aralıkları, gün ve saat sırasıyla.</summary>
    internal static async Task<IReadOnlyList<AvailabilityWindow>> LoadWindowsAsync(
        IApplicationDbContext db, int advisorId, CancellationToken cancellationToken)
    {
        var rows = await db.AdvisorAvailabilities.AsNoTracking()
            .Where(a => a.AdvisorId == advisorId)
            .ToListAsync(cancellationToken);
        return rows.Select(ToWindow).OrderBy(w => w.DayOfWeek).ThenBy(w => w.StartTime).ToList();
    }

    private static AvailabilityWindow ToWindow(AdvisorAvailability a) => new(a.DayOfWeek, a.StartTime, a.EndTime);

    private static ServiceResult<AvailabilityResponse> Forbidden() =>
        ServiceResult<AvailabilityResponse>.Fail(ServiceError.Forbidden, "Müsaitlik saatlerini yalnızca danışmanlar düzenleyebilir.");
}
