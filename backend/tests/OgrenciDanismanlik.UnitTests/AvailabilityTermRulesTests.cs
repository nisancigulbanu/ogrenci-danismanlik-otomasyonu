using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.UnitTests;

/// <summary>Döneme göre müsaitliğin saf kuralları (8.5): tarih → dönem, sonraki / önceki dönem, düzenlenebilirlik.</summary>
public class AvailabilityTermRulesTests
{
    private static readonly AvailabilityTermKey Fall26 = new("2026-2027", TermSeason.Fall);
    private static readonly AvailabilityTermKey Spring27 = new("2026-2027", TermSeason.Spring);
    private static readonly AvailabilityTermKey Fall27 = new("2027-2028", TermSeason.Fall);
    private static readonly AvailabilityTermKey Spring26 = new("2025-2026", TermSeason.Spring);

    /// <summary>OBİS takvimi: güz 15 Eyl – 20 Oca, bahar 16 Şub – 12 Haz, yaz okulu 1 Tem – 15 Ağu.</summary>
    private static readonly TermPeriod[] Known =
    [
        new("2026-2027", TermSeason.Fall, new DateOnly(2026, 9, 15), new DateOnly(2027, 1, 20)),
        new("2026-2027", TermSeason.Spring, new DateOnly(2027, 2, 16), new DateOnly(2027, 6, 12)),
        new("2026-2027", TermSeason.Summer, new DateOnly(2027, 7, 1), new DateOnly(2027, 8, 15))
    ];

    [Theory]
    [InlineData(2026, 9, 1, "2026-2027", TermSeason.Fall)]
    [InlineData(2026, 12, 31, "2026-2027", TermSeason.Fall)]
    [InlineData(2027, 1, 31, "2026-2027", TermSeason.Fall)]
    [InlineData(2027, 2, 1, "2026-2027", TermSeason.Spring)]
    [InlineData(2027, 8, 31, "2026-2027", TermSeason.Spring)]
    public void Month_rule_maps_september_to_january_to_fall_and_february_to_august_to_spring(
        int year, int month, int day, string academicYear, TermSeason season)
    {
        Assert.Equal(new AvailabilityTermKey(academicYear, season), AvailabilityTermRules.InferFromMonth(new DateOnly(year, month, day)));
    }

    [Fact]
    public void Known_obis_term_wins_over_month_rule()
    {
        // OBİS güzü şubata uzatmışsa 5 Şubat güzdür (ay kuralı baharı söylerdi)
        var lateFall = new TermPeriod("2026-2027", TermSeason.Fall, new DateOnly(2026, 9, 15), new DateOnly(2027, 2, 10));

        Assert.Equal(Fall26, AvailabilityTermRules.ForDate(new DateOnly(2027, 2, 5), [lateFall]));
        Assert.Equal(Spring27, AvailabilityTermRules.ForDate(new DateOnly(2027, 2, 11), [lateFall]));
    }

    [Theory]
    [InlineData(2026, 10, 5, TermSeason.Fall)]       // güz içinde
    [InlineData(2027, 1, 25, TermSeason.Fall)]       // dönem arası, ocak: ay kuralı
    [InlineData(2027, 2, 10, TermSeason.Spring)]     // dönem arası, şubat: ay kuralı
    [InlineData(2027, 7, 10, TermSeason.Spring)]     // yaz okulu: ayrı program yok, ay kuralıyla bahar
    public void Date_falls_into_obis_term_or_month_rule(int year, int month, int day, TermSeason season)
    {
        Assert.Equal(new AvailabilityTermKey("2026-2027", season), AvailabilityTermRules.ForDate(new DateOnly(year, month, day), Known));
    }

    [Fact]
    public void Next_and_previous_terms_alternate_fall_and_spring()
    {
        Assert.Equal(Spring27, AvailabilityTermRules.Next(Fall26));
        Assert.Equal(Fall27, AvailabilityTermRules.Next(Spring27));
        Assert.Equal(Fall26, AvailabilityTermRules.Previous(Spring27));
        Assert.Equal(Spring26, AvailabilityTermRules.Previous(Fall26));
        Assert.True(AvailabilityTermRules.Order(Spring26) < AvailabilityTermRules.Order(Fall26));
        Assert.True(AvailabilityTermRules.Order(Fall26) < AvailabilityTermRules.Order(Spring27));
    }

    [Fact]
    public void Only_current_and_next_terms_are_editable()
    {
        Assert.True(AvailabilityTermRules.IsEditable(Fall26, current: Fall26));
        Assert.True(AvailabilityTermRules.IsEditable(Spring27, current: Fall26));
        Assert.False(AvailabilityTermRules.IsEditable(Spring26, current: Fall26));
        Assert.False(AvailabilityTermRules.IsEditable(Fall27, current: Fall26));
    }

    [Theory]
    [InlineData("2026-2027", true)]
    [InlineData("2026-2028", false)]
    [InlineData("2026", false)]
    [InlineData("26-27", false)]
    [InlineData("2026-2027x", false)]
    [InlineData(null, false)]
    public void Academic_year_must_be_two_consecutive_years(string? value, bool valid)
    {
        Assert.Equal(valid, AvailabilityTermRules.IsValidAcademicYear(value));
    }

    [Fact]
    public void Weekly_minutes_sums_all_windows()
    {
        AvailabilityWindow[] windows =
        [
            new(DayOfWeek.Monday, new TimeOnly(10, 0), new TimeOnly(11, 0)),
            new(DayOfWeek.Monday, new TimeOnly(14, 0), new TimeOnly(14, 40)),
            new(DayOfWeek.Friday, new TimeOnly(9, 0), new TimeOnly(12, 0))
        ];

        Assert.Equal(60 + 40 + 180, AvailabilityTermRules.WeeklyMinutes(windows));
        Assert.Equal(0, AvailabilityTermRules.WeeklyMinutes([]));
    }

    [Fact]
    public void Term_label_uses_academic_format()
    {
        Assert.Equal("2026–2027 Güz", Fall26.Label);
        Assert.Equal("2026–2027 Bahar", Spring27.Label);
    }

    // --- Dönemler arası dilim üretimi ---

    [Fact]
    public void A_week_spanning_two_terms_takes_each_days_program()
    {
        // OBİS'te güz 27 Ocak 2027 çarşamba biter; sonrası dönem arası: ocak günleri ay kuralıyla yine güz,
        // şubatın ilk haftası (1 Şubat pazartesi) ay kuralıyla bahar
        var fallOnly = new TermPeriod("2026-2027", TermSeason.Fall, new DateOnly(2026, 9, 15), new DateOnly(2027, 1, 27));
        var schedule = new AvailabilitySchedule([fallOnly], new Dictionary<AvailabilityTermKey, IReadOnlyList<AvailabilityWindow>>
        {
            [Fall26] = [new(DayOfWeek.Monday, new TimeOnly(10, 0), new TimeOnly(10, 40)),
                        new(DayOfWeek.Friday, new TimeOnly(10, 0), new TimeOnly(10, 20))],
            [Spring27] = [new(DayOfWeek.Tuesday, new TimeOnly(14, 0), new TimeOnly(14, 20)),
                          new(DayOfWeek.Friday, new TimeOnly(15, 0), new TimeOnly(15, 20))]
        });

        // 25 Ocak 2027 pazartesi: pazartesi güz (27 Ocak'a kadar), cuma 29 Ocak ay kuralıyla güz
        var lastFallWeek = AppointmentRules.GenerateSlots(schedule, new DateOnly(2027, 1, 25), 20);
        Assert.Equal(
            [(new DateOnly(2027, 1, 25), new TimeOnly(10, 0)), (new DateOnly(2027, 1, 25), new TimeOnly(10, 20)),
             (new DateOnly(2027, 1, 29), new TimeOnly(10, 0))],
            lastFallWeek.Select(s => (s.Date, s.StartTime)));

        // 1 Şubat 2027 pazartesi: bahar programı (salı 14:00, cuma 15:00)
        var firstSpringWeek = AppointmentRules.GenerateSlots(schedule, new DateOnly(2027, 2, 1), 20);
        Assert.Equal(
            [(new DateOnly(2027, 2, 2), new TimeOnly(14, 0)), (new DateOnly(2027, 2, 5), new TimeOnly(15, 0))],
            firstSpringWeek.Select(s => (s.Date, s.StartTime)));
    }

    [Fact]
    public void A_week_whose_days_change_term_mid_week_mixes_programs()
    {
        // Bahar 3 Şubat çarşamba başlıyor ve OBİS'te güz 2 Şubat'a kadar sürüyor
        var fall = new TermPeriod("2026-2027", TermSeason.Fall, new DateOnly(2026, 9, 15), new DateOnly(2027, 2, 2));
        var spring = new TermPeriod("2026-2027", TermSeason.Spring, new DateOnly(2027, 2, 3), new DateOnly(2027, 6, 12));
        var everyDay = Enumerable.Range(1, 5).Select(d => new AvailabilityWindow((DayOfWeek)d, new TimeOnly(9, 0), new TimeOnly(9, 20))).ToList();
        var schedule = new AvailabilitySchedule([fall, spring], new Dictionary<AvailabilityTermKey, IReadOnlyList<AvailabilityWindow>>
        {
            [Fall26] = everyDay
        });

        var slots = AppointmentRules.GenerateSlots(schedule, new DateOnly(2027, 2, 1), 20);

        // Yalnızca güze düşen pazartesi ve salı; baharın programı girilmemiş
        Assert.Equal([new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 2)], slots.Select(s => s.Date));
        Assert.True(AppointmentRules.IsWithinAvailability(new DateOnly(2027, 2, 2), new TimeOnly(9, 0), schedule, 20));
        Assert.False(AppointmentRules.IsWithinAvailability(new DateOnly(2027, 2, 3), new TimeOnly(9, 0), schedule, 20));
        Assert.Equal("Seçilen saat danışmanın müsait saatlerinden biri değil.",
            AppointmentRules.ValidateSlot(new DateOnly(2027, 2, 3), new TimeOnly(9, 0), schedule, 20,
                new DateTime(2027, 1, 29, 12, 0, 0), horizonDays: 28));
    }

    [Fact]
    public void Replacing_one_terms_program_keeps_the_others()
    {
        var schedule = new AvailabilitySchedule([], new Dictionary<AvailabilityTermKey, IReadOnlyList<AvailabilityWindow>>
        {
            [Fall26] = [new(DayOfWeek.Monday, new TimeOnly(10, 0), new TimeOnly(11, 0))]
        });

        var changed = schedule.With(Spring27, [new(DayOfWeek.Friday, new TimeOnly(9, 0), new TimeOnly(10, 0))]);

        Assert.Single(changed.WindowsOf(Fall26));
        Assert.Equal(DayOfWeek.Friday, Assert.Single(changed.WindowsOf(Spring27)).DayOfWeek);
        Assert.Empty(schedule.WindowsOf(Spring27));     // asıl program değişmedi
    }
}
