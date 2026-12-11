using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Appointments;

public interface IAvailabilityService
{
    /// <summary>Seçilen dönemin (boşsa güncel dönemin) programı.</summary>
    Task<ServiceResult<AvailabilityResponse>> GetMineAsync(
        string? academicYear, TermSeason? season, CancellationToken cancellationToken = default);

    Task<ServiceResult<AvailabilityResponse>> ReplaceMineAsync(AvailabilityRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// Danışmanın döneme göre haftalık müsaitliği (rapor F9, 8.5). Yalnızca danışman kendi müsaitliğini görür ve değiştirir.
/// Her dönemin (güz / bahar) kendi programı vardır; güncel ve bir sonraki dönem değiştirilebilir, geçmiş dönemler
/// salt okunurdur. Değişiklik mevcut randevuları etkilemez; yalnızca bundan sonraki talepler yeni dilimlerden yapılır.
/// </summary>
public class AvailabilityService(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IAppClock clock,
    IOptions<AppointmentOptions> options) : IAvailabilityService
{
    public async Task<ServiceResult<AvailabilityResponse>> GetMineAsync(
        string? academicYear, TermSeason? season, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsInRole(Roles.Advisor) || currentUser.AdvisorId is not { } advisorId)
        {
            return Forbidden();
        }
        var current = await CurrentTermAsync(db, clock, cancellationToken);
        var (term, error) = ResolveTerm(academicYear, season, current);
        if (error is not null)
        {
            return ServiceResult<AvailabilityResponse>.Fail(ServiceError.Validation, error);
        }
        return ServiceResult<AvailabilityResponse>.Ok(await LoadAsync(advisorId, term!, current, cancellationToken));
    }

    public async Task<ServiceResult<AvailabilityResponse>> ReplaceMineAsync(
        AvailabilityRequest request, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsInRole(Roles.Advisor) || currentUser.AdvisorId is not { } advisorId)
        {
            return Forbidden();
        }
        var current = await CurrentTermAsync(db, clock, cancellationToken);
        var (term, termError) = ResolveEditableTerm(request.AcademicYear, request.Season, current);
        if (termError is not null)
        {
            return ServiceResult<AvailabilityResponse>.Fail(ServiceError.Validation, termError);
        }
        var windows = request.Windows ?? [];
        if (AppointmentRules.ValidateAvailability(windows, options.Value.SlotMinutes) is { } error)
        {
            return ServiceResult<AvailabilityResponse>.Fail(ServiceError.Validation, error);
        }

        // Aynı aralıklar yeniden gönderildiyse dokunulmaz; böylece audit log'a gereksiz silme/ekleme yazılmaz.
        // Yalnızca seçilen dönemin satırları değişir; diğer dönemlerin programı korunur.
        var existing = await db.AdvisorAvailabilities
            .Where(a => a.AdvisorId == advisorId && a.AcademicYear == term!.AcademicYear && a.Season == term.Season)
            .ToListAsync(cancellationToken);
        var incoming = windows.Distinct().ToHashSet();
        db.AdvisorAvailabilities.RemoveRange(existing.Where(e => !incoming.Contains(ToWindow(e))));
        var kept = existing.Select(ToWindow).ToHashSet();
        db.AdvisorAvailabilities.AddRange(incoming.Where(w => !kept.Contains(w)).Select(w => new AdvisorAvailability
        {
            AdvisorId = advisorId,
            AcademicYear = term!.AcademicYear,
            Season = term.Season,
            DayOfWeek = w.DayOfWeek,
            StartTime = w.StartTime,
            EndTime = w.EndTime
        }));
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<AvailabilityResponse>.Ok(await LoadAsync(advisorId, term!, current, cancellationToken));
    }

    private async Task<AvailabilityResponse> LoadAsync(
        int advisorId, AvailabilityTermKey term, AvailabilityTermKey current, CancellationToken cancellationToken)
    {
        var rows = await db.AdvisorAvailabilities.AsNoTracking()
            .Where(a => a.AdvisorId == advisorId)
            .ToListAsync(cancellationToken);
        var withWindows = rows.Select(r => new AvailabilityTermKey(r.AcademicYear, r.Season)).ToHashSet();
        var windows = SortWindows(rows.Where(r => r.AcademicYear == term.AcademicYear && r.Season == term.Season));
        return new AvailabilityResponse(
            options.Value.SlotMinutes, options.Value.BookingHorizonDays,
            term.AcademicYear, term.Season, term.Label, AvailabilityTermRules.IsEditable(term, current),
            windows, TermOptions(current, withWindows, term, editable: true));
    }

    // --- Ortak yardımcılar (randevu servisi ve bölüm çıktısı da kullanır) ---

    /// <summary>
    /// Dönem seçicinin dönemleri, yeniden eskiye: sonraki, güncel, program girilmiş diğer dönemler ve istenen dönem.
    /// editable=false (bölüm başkanı) ise hiçbiri düzenlenebilir işaretlenmez.
    /// </summary>
    internal static IReadOnlyList<AvailabilityTermOption> TermOptions(
        AvailabilityTermKey current, IReadOnlySet<AvailabilityTermKey> withWindows, AvailabilityTermKey? selected, bool editable)
    {
        var next = AvailabilityTermRules.Next(current);
        var all = new HashSet<AvailabilityTermKey>(withWindows) { current, next };
        if (selected is not null)
        {
            all.Add(selected);
        }
        // Sonraki dönemden sonraki programlar gösterilmez (oluşturulamazlar; yalnızca istenirse görünür)
        return all
            .Where(t => AvailabilityTermRules.Order(t) <= AvailabilityTermRules.Order(next) || t == selected)
            .OrderByDescending(AvailabilityTermRules.Order)
            .Select(t => new AvailabilityTermOption(t.AcademicYear, t.Season, t.Label, t == current,
                editable && AvailabilityTermRules.IsEditable(t, current), withWindows.Contains(t)))
            .ToList();
    }

    /// <summary>
    /// İstenen dönem: ikisi de boşsa güncel dönem; ikisi birlikte verilmeli, akademik yıl "2026-2027" biçiminde ve dönem
    /// güz ya da bahar olmalı. Hata varsa Error dolu.
    /// </summary>
    internal static (AvailabilityTermKey? Term, string? Error) ResolveTerm(
        string? academicYear, TermSeason? season, AvailabilityTermKey current)
    {
        if (academicYear is null && season is null)
        {
            return (current, null);
        }
        if (academicYear is null || season is null)
        {
            return (null, "Dönem için akademik yıl ve dönem türü birlikte verilmelidir.");
        }
        if (!AvailabilityTermRules.IsValidAcademicYear(academicYear))
        {
            return (null, "Akademik yıl \"2026-2027\" biçiminde olmalıdır.");
        }
        if (!Enum.IsDefined(season.Value) || !AvailabilityTermRules.IsProgramSeason(season.Value))
        {
            return (null, "Müsaitlik yalnızca güz ve bahar dönemleri için tanımlanır.");
        }
        return (new AvailabilityTermKey(academicYear, season.Value), null);
    }

    /// <summary>ResolveTerm + yalnızca güncel ve bir sonraki dönem değiştirilebilir.</summary>
    internal static (AvailabilityTermKey? Term, string? Error) ResolveEditableTerm(
        string? academicYear, TermSeason? season, AvailabilityTermKey current)
    {
        var (term, error) = ResolveTerm(academicYear, season, current);
        if (error is not null)
        {
            return (null, error);
        }
        return AvailabilityTermRules.IsEditable(term!, current)
            ? (term, null)
            : (null, $"Yalnızca bu dönemin ({current.Label}) ve sonraki dönemin ({AvailabilityTermRules.Next(current).Label}) saatleri değiştirilebilir.");
    }

    /// <summary>OBİS'ten gelen dönemlerin tarih aralıkları (yalnızca güz / bahar).</summary>
    public static async Task<IReadOnlyList<TermPeriod>> LoadKnownTermsAsync(IApplicationDbContext db, CancellationToken cancellationToken) =>
        await db.Terms.AsNoTracking()
            .Where(t => t.Season == TermSeason.Fall || t.Season == TermSeason.Spring)
            .Select(t => new TermPeriod(t.AcademicYear, t.Season, t.StartDate, t.EndDate))
            .ToListAsync(cancellationToken);

    /// <summary>Bugünün müsaitlik dönemi (dilim üretimiyle aynı kural: OBİS dönemi, yoksa ay kuralı).</summary>
    public static async Task<AvailabilityTermKey> CurrentTermAsync(
        IApplicationDbContext db, IAppClock clock, CancellationToken cancellationToken) =>
        AvailabilityTermRules.ForDate(clock.Today, await LoadKnownTermsAsync(db, cancellationToken));

    /// <summary>Danışmanın tüm dönem programları ve tarih → dönem eşlemesi.</summary>
    internal static async Task<AvailabilitySchedule> LoadScheduleAsync(
        IApplicationDbContext db, int advisorId, CancellationToken cancellationToken)
    {
        var rows = await db.AdvisorAvailabilities.AsNoTracking()
            .Where(a => a.AdvisorId == advisorId)
            .ToListAsync(cancellationToken);
        var programs = rows
            .GroupBy(r => new AvailabilityTermKey(r.AcademicYear, r.Season))
            .ToDictionary(g => g.Key, g => SortWindows(g));
        return new AvailabilitySchedule(await LoadKnownTermsAsync(db, cancellationToken), programs);
    }

    /// <summary>Aralıklar gün ve saat sırasıyla.</summary>
    internal static IReadOnlyList<AvailabilityWindow> SortWindows(IEnumerable<AdvisorAvailability> rows) =>
        rows.Select(ToWindow).OrderBy(w => w.DayOfWeek).ThenBy(w => w.StartTime).ToList();

    private static AvailabilityWindow ToWindow(AdvisorAvailability a) => new(a.DayOfWeek, a.StartTime, a.EndTime);

    private static ServiceResult<AvailabilityResponse> Forbidden() =>
        ServiceResult<AvailabilityResponse>.Fail(ServiceError.Forbidden, "Müsaitlik saatlerini yalnızca danışmanlar düzenleyebilir.");
}
