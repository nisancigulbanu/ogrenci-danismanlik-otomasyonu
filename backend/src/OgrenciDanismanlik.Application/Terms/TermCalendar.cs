using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Terms;

/// <summary>Güncel dönem bilgisi (üst bardaki "2026–2027 Güz" rozeti için).</summary>
public sealed record CurrentTerm(string AcademicYear, TermSeason Season, string Label, DateOnly StartDate, DateOnly EndDate, bool IsInSession);

public interface ITermCalendar
{
    /// <summary>Bugünü içeren dönem; dönem arasındaysak en son başlamış dönem. Hiç dönem yoksa null.</summary>
    Task<Term?> GetCurrentTermAsync(CancellationToken cancellationToken = default);

    Task<CurrentTerm?> GetCurrentTermInfoAsync(CancellationToken cancellationToken = default);
}

public class TermCalendar(IApplicationDbContext db, TimeProvider time) : ITermCalendar
{
    public Task<Term?> GetCurrentTermAsync(CancellationToken cancellationToken = default)
    {
        var today = Today();
        return db.Terms.AsNoTracking()
            .Where(t => t.StartDate <= today)
            .OrderByDescending(t => t.StartDate)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<CurrentTerm?> GetCurrentTermInfoAsync(CancellationToken cancellationToken = default)
    {
        var term = await GetCurrentTermAsync(cancellationToken);
        if (term is null)
        {
            return null;
        }
        var today = Today();
        return new CurrentTerm(term.AcademicYear, term.Season, TermLabels.FormatAcademic(term.AcademicYear, term.Season),
            term.StartDate, term.EndDate, today <= term.EndDate);
    }

    private DateOnly Today() => DateOnly.FromDateTime(time.GetLocalNow().DateTime);
}
