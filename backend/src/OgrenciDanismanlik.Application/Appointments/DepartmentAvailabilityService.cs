using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Appointments;

/// <summary>Bölüm danışmanının dönemdeki haftalık görüşme saatleri. Windows boşsa program girilmemiştir.</summary>
public sealed record DepartmentAvailabilityAdvisor(
    int AdvisorId,
    string Title,
    string FirstName,
    string LastName,
    string Email,
    IReadOnlyList<AvailabilityWindow> Windows,
    int WeeklyMinutes)
{
    public string FullName => $"{Title} {FirstName} {LastName}";
}

/// <summary>
/// Bölümün bir dönemdeki görüşme saatleri (8.5): bölüm başkanının ekranı ve Excel / PDF çıktısı aynı veriden.
/// Advisors: bölümün aktif danışmanları (soyada göre). Terms: dönem seçicinin dönemleri (hiçbiri düzenlenebilir değil).
/// </summary>
public sealed record DepartmentAvailability(
    string DepartmentName,
    string FacultyName,
    string AcademicYear,
    TermSeason Season,
    string TermLabel,
    int SlotMinutes,
    IReadOnlyList<DepartmentAvailabilityAdvisor> Advisors,
    IReadOnlyList<AvailabilityTermOption> Terms)
{
    public int MissingCount => Advisors.Count(a => a.Windows.Count == 0);
}

public enum AvailabilityExportFormat
{
    Xlsx,
    Pdf
}

/// <summary>Bölüm görüşme saatleri Excel dosyası (Infrastructure, ClosedXML).</summary>
public interface IDepartmentAvailabilityExcelWriter
{
    byte[] Write(DepartmentAvailability data, DateTime generatedAtLocal);
}

/// <summary>Bölüm görüşme saatleri PDF tablosu (Infrastructure, QuestPDF).</summary>
public interface IDepartmentAvailabilityPdfWriter
{
    byte[] Write(DepartmentAvailability data, DateTime generatedAtLocal);
}

public interface IDepartmentAvailabilityService
{
    /// <summary>Bölümün seçilen dönemdeki (boşsa güncel dönemdeki) görüşme saatleri.</summary>
    Task<ServiceResult<DepartmentAvailability>> GetAsync(
        string? academicYear, TermSeason? season, CancellationToken cancellationToken = default);

    /// <summary>GetAsync ile aynı veri; dışa aktarma işlem kaydına yazılır.</summary>
    Task<ServiceResult<DepartmentAvailability>> ExportAsync(
        string? academicYear, TermSeason? season, AvailabilityExportFormat format, CancellationToken cancellationToken = default);
}

/// <summary>
/// Bölüm başkanına döneme göre görüşme saatleri (8.5). Yalnızca bölüm yetkilisi (bölüm başkanı görünümü) kendi
/// bölümünün aktif danışmanlarını görür; salt okunurdur. Danışman, öğrenci ve sistem yöneticisi göremez.
/// Öğrenci verisi içermez; danışman adı ve kurumsal e-postası zaten bölümde herkesin bildiği bilgidir.
/// </summary>
public class DepartmentAvailabilityService(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IAppClock clock,
    IOptions<AppointmentOptions> options,
    IAuditLogger audit) : IDepartmentAvailabilityService
{
    public Task<ServiceResult<DepartmentAvailability>> GetAsync(
        string? academicYear, TermSeason? season, CancellationToken cancellationToken = default) =>
        BuildAsync(academicYear, season, cancellationToken);

    public async Task<ServiceResult<DepartmentAvailability>> ExportAsync(
        string? academicYear, TermSeason? season, AvailabilityExportFormat format, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(format))
        {
            return Fail(ServiceError.Validation, "Çıktı biçimi xlsx ya da pdf olmalıdır.");
        }
        var result = await BuildAsync(academicYear, season, cancellationToken);
        if (result.Value is { } data)
        {
            await audit.LogAsync(AuditActions.DepartmentAvailabilityExported, currentUser.UserId, nameof(Department),
                currentUser.DepartmentId?.ToString(),
                details: $"{format.ToString().ToLowerInvariant()}; {data.AcademicYear} {data.Season}; " +
                         $"{data.Advisors.Count} danışman, {data.MissingCount} programı girilmemiş",
                cancellationToken: cancellationToken);
        }
        return result;
    }

    private async Task<ServiceResult<DepartmentAvailability>> BuildAsync(
        string? academicYear, TermSeason? season, CancellationToken cancellationToken)
    {
        if (!currentUser.IsInRole(Roles.DepartmentAdmin) || currentUser.DepartmentId is not { } departmentId)
        {
            return Fail(ServiceError.Forbidden, "Bölüm görüşme saatlerini yalnızca bölüm başkanı görebilir.");
        }
        var current = await AvailabilityService.CurrentTermAsync(db, clock, cancellationToken);
        var (term, error) = AvailabilityService.ResolveTerm(academicYear, season, current);
        if (error is not null)
        {
            return Fail(ServiceError.Validation, error);
        }

        var department = await db.Departments.AsNoTracking()
            .Where(d => d.Id == departmentId)
            .Select(d => new { d.Name, d.FacultyName })
            .SingleOrDefaultAsync(cancellationToken);
        if (department is null)
        {
            return Fail(ServiceError.NotFound, "Bölüm bulunamadı.");
        }

        var advisors = await db.Advisors.AsNoTracking()
            .Where(a => a.DepartmentId == departmentId && a.IsActive)
            .OrderBy(a => EF.Functions.Collate(a.LastName, StudentQueryService.TurkishCollation))
            .ThenBy(a => EF.Functions.Collate(a.FirstName, StudentQueryService.TurkishCollation))
            .ThenBy(a => a.StaffCode)
            .Select(a => new { a.Id, a.Title, a.FirstName, a.LastName, a.Email })
            .ToListAsync(cancellationToken);
        var advisorIds = advisors.Select(a => a.Id).ToList();
        var rows = await db.AdvisorAvailabilities.AsNoTracking()
            .Where(w => advisorIds.Contains(w.AdvisorId))
            .ToListAsync(cancellationToken);

        var selected = rows.Where(r => r.AcademicYear == term!.AcademicYear && r.Season == term.Season).ToLookup(r => r.AdvisorId);
        var items = advisors.Select(a =>
        {
            var windows = AvailabilityService.SortWindows(selected[a.Id]);
            return new DepartmentAvailabilityAdvisor(a.Id, a.Title, a.FirstName, a.LastName, a.Email, windows,
                AvailabilityTermRules.WeeklyMinutes(windows));
        }).ToList();
        var withWindows = rows.Select(r => new AvailabilityTermKey(r.AcademicYear, r.Season)).ToHashSet();

        return ServiceResult<DepartmentAvailability>.Ok(new DepartmentAvailability(
            department.Name, department.FacultyName, term!.AcademicYear, term.Season, term.Label, options.Value.SlotMinutes,
            items, AvailabilityService.TermOptions(current, withWindows, term, editable: false)));
    }

    private static ServiceResult<DepartmentAvailability> Fail(ServiceError error, string message) =>
        ServiceResult<DepartmentAvailability>.Fail(error, message);
}
