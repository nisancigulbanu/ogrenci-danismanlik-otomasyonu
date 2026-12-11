using System.Text.RegularExpressions;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Appointments;

/// <summary>Müsaitlik programının dönemi (8.5): akademik yıl + güz / bahar, ör. ("2026-2027", Güz).</summary>
public sealed record AvailabilityTermKey(string AcademicYear, TermSeason Season)
{
    public string Label => TermLabels.FormatAcademic(AcademicYear, Season);
    public override string ToString() => $"{AcademicYear} {Season}";
}

/// <summary>OBİS'ten gelen bir dönemin tarih aralığı (tarih → dönem eşlemesi için).</summary>
public sealed record TermPeriod(string AcademicYear, TermSeason Season, DateOnly StartDate, DateOnly EndDate);

/// <summary>
/// Döneme göre müsaitliğin saf kuralları (8.5, birim testli). Bir tarih OBİS'teki bir güz / bahar döneminin aralığındaysa
/// o döneme düşer; değilse (henüz gelmemiş dönem, dönem arası) ay kuralı uygulanır: Eylül–Ocak güz, Şubat–Ağustos bahar.
/// Yaz okulu için ayrı program yoktur; yaz dönemi tarihleri ay kuralıyla bahara düşer.
/// </summary>
public static partial class AvailabilityTermRules
{
    [GeneratedRegex(@"^\d{4}-\d{4}$")]
    private static partial Regex AcademicYearPattern();

    public static bool IsProgramSeason(TermSeason season) => season is TermSeason.Fall or TermSeason.Spring;

    /// <summary>"2026-2027" biçiminde ve ikinci yıl birincinin bir fazlası mı?</summary>
    public static bool IsValidAcademicYear(string? academicYear) =>
        academicYear is not null && AcademicYearPattern().IsMatch(academicYear)
        && int.Parse(academicYear[5..]) == int.Parse(academicYear[..4]) + 1;

    public static string AcademicYearStartingIn(int year) => $"{year}-{year + 1}";

    /// <summary>Ay kuralı: Eylül–Aralık o yılın güzü, Ocak bir önceki yılın güzü, Şubat–Ağustos bir önceki yılın baharı.</summary>
    public static AvailabilityTermKey InferFromMonth(DateOnly date) => date.Month switch
    {
        >= 9 => new(AcademicYearStartingIn(date.Year), TermSeason.Fall),
        1 => new(AcademicYearStartingIn(date.Year - 1), TermSeason.Fall),
        _ => new(AcademicYearStartingIn(date.Year - 1), TermSeason.Spring)
    };

    /// <summary>Tarihin dönemi: tarihi içeren OBİS güz / bahar dönemi, yoksa ay kuralı.</summary>
    public static AvailabilityTermKey ForDate(DateOnly date, IEnumerable<TermPeriod> knownTerms)
    {
        var known = knownTerms
            .Where(t => IsProgramSeason(t.Season) && t.StartDate <= date && date <= t.EndDate)
            .OrderByDescending(t => t.StartDate)
            .FirstOrDefault();
        return known is null ? InferFromMonth(date) : new AvailabilityTermKey(known.AcademicYear, known.Season);
    }

    /// <summary>
    /// Dönemin ilk ve son günü (ForDate'e göre bu döneme düşen günler). OBİS dönemi ay kuralının sınırlarını aşabildiği
    /// için gün gün bakılır (en fazla ~1 yıl). Belge arşivi (8.6) bu aralıkla süzülür.
    /// </summary>
    public static (DateOnly Start, DateOnly End) Span(AvailabilityTermKey term, IReadOnlyCollection<TermPeriod> knownTerms)
    {
        var year = StartYear(term);
        var (monthStart, monthEnd) = term.Season == TermSeason.Fall
            ? (new DateOnly(year, 9, 1), new DateOnly(year + 1, 1, 31))
            : (new DateOnly(year + 1, 2, 1), new DateOnly(year + 1, 8, 31));
        DateOnly? start = null, end = null;
        for (var day = monthStart.AddDays(-120); day <= monthEnd.AddDays(120); day = day.AddDays(1))
        {
            if (ForDate(day, knownTerms) == term)
            {
                start ??= day;
                end = day;
            }
        }
        return (start ?? monthStart, end ?? monthEnd);
    }

    /// <summary>Güzden sonra aynı yılın baharı, bahardan sonra bir sonraki yılın güzü.</summary>
    public static AvailabilityTermKey Next(AvailabilityTermKey term) => term.Season == TermSeason.Fall
        ? term with { Season = TermSeason.Spring }
        : new(AcademicYearStartingIn(StartYear(term) + 1), TermSeason.Fall);

    public static AvailabilityTermKey Previous(AvailabilityTermKey term) => term.Season == TermSeason.Spring
        ? term with { Season = TermSeason.Fall }
        : new(AcademicYearStartingIn(StartYear(term) - 1), TermSeason.Spring);

    /// <summary>Kronolojik sıralama anahtarı (yıl × 2 + dönem).</summary>
    public static int Order(AvailabilityTermKey term) => StartYear(term) * 2 + (term.Season == TermSeason.Spring ? 1 : 0);

    /// <summary>Danışman yalnızca güncel ve bir sonraki dönemin programını değiştirebilir; geçmiş dönemler arşivdir.</summary>
    public static bool IsEditable(AvailabilityTermKey term, AvailabilityTermKey current) =>
        term == current || term == Next(current);

    /// <summary>Haftalık toplam saat (dakika) — çıktıdaki "haftalık toplam" sütunu.</summary>
    public static int WeeklyMinutes(IEnumerable<AvailabilityWindow> windows) =>
        windows.Sum(w => (int)(w.EndTime - w.StartTime).TotalMinutes);

    private static int StartYear(AvailabilityTermKey term) => int.Parse(term.AcademicYear[..4]);
}

/// <summary>
/// Bir danışmanın tüm dönem programları ve tarih → dönem eşlemesi: bir günün dilimleri o günün dönemindeki
/// haftalık aralıklardan üretilir. Randevu ufku iki döneme yayılırsa her gün kendi döneminin saatlerini alır.
/// </summary>
public sealed class AvailabilitySchedule(
    IReadOnlyCollection<TermPeriod> knownTerms,
    IReadOnlyDictionary<AvailabilityTermKey, IReadOnlyList<AvailabilityWindow>> programs)
{
    public AvailabilityTermKey TermOf(DateOnly date) => AvailabilityTermRules.ForDate(date, knownTerms);

    public IReadOnlyList<AvailabilityWindow> WindowsFor(DateOnly date) => WindowsOf(TermOf(date));

    public IReadOnlyList<AvailabilityWindow> WindowsOf(AvailabilityTermKey term) =>
        programs.TryGetValue(term, out var windows) ? windows : [];

    /// <summary>Bir dönemin programı yerine verilen aralıklar konmuş kopya (kaydetmeden önce etki hesabı için).</summary>
    public AvailabilitySchedule With(AvailabilityTermKey term, IReadOnlyList<AvailabilityWindow> windows)
    {
        var copy = programs.ToDictionary(p => p.Key, p => p.Value);
        copy[term] = windows;
        return new AvailabilitySchedule(knownTerms, copy);
    }
}
