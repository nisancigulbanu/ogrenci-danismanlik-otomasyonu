using System.Net;
using System.Net.Http.Json;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>
/// Döneme göre müsaitlik ve bölüm başkanına görüşme saatleri çıktısı (8.5). OBİS'te iki dönem var: bu dönem bugünden
/// 6 gün sonra biter, sonraki dönem 7. gün başlar; böylece randevu ufku iki döneme yayılır.
/// </summary>
[Collection(DatabaseCollection.Name)]
public class AvailabilityTermsApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string AdvisorA1 = "a1";
    private const string AdvisorA2 = "a2";
    private const string Student = "220201034";
    private const string DepartmentHead = "bolum.admin";
    private const string OtherDepartmentHead = "diger.bolum";

    private static readonly DateOnly Today = TestClock.Today;

    /// <summary>Bugünün dönemi (OBİS'te bugünü içeren dönem) ve ardındaki dönem.</summary>
    private static readonly AvailabilityTermKey Current = AvailabilityTermRules.InferFromMonth(Today);
    private static readonly AvailabilityTermKey Next = AvailabilityTermRules.Next(Current);
    private static readonly DateOnly NextStart = Today.AddDays(7);

    private static readonly AvailabilityWindow[] AllDay = Enumerable.Range(1, 5)
        .Select(d => new AvailabilityWindow((DayOfWeek)d, new TimeOnly(8, 0), new TimeOnly(20, 0)))
        .ToArray();

    private Seed _seed = null!;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        _seed = await SeedAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // --- Danışmanın dönem programları ---

    [Fact]
    public async Task Each_term_has_its_own_program()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        var saved = await client.PutAsJsonAsync("/api/availability/me", new AvailabilityRequest(
            [new(DayOfWeek.Tuesday, new TimeOnly(9, 0), new TimeOnly(10, 0))], Next.AcademicYear, Next.Season), TestUsers.Json);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var next = (await saved.Content.ReadFromJsonAsync<AvailabilityResponse>(TestUsers.Json))!;
        Assert.Equal((Next.AcademicYear, Next.Season, true), (next.AcademicYear, next.Season, next.IsEditable));
        Assert.Equal(DayOfWeek.Tuesday, Assert.Single(next.Windows).DayOfWeek);

        // Güncel dönemin programı değişmedi; dönem verilmeyince güncel dönem gelir
        var current = (await client.GetFromJsonAsync<AvailabilityResponse>("/api/availability/me", TestUsers.Json))!;
        Assert.Equal((Current.AcademicYear, Current.Season), (current.AcademicYear, current.Season));
        Assert.Equal(AllDay.Length, current.Windows.Count);
        Assert.Equal(Current.Label, current.TermLabel);

        // Dönem seçici: sonraki, güncel ve program girilmiş geçmiş dönem; yalnızca ilk ikisi düzenlenebilir
        var previous = AvailabilityTermRules.Previous(Current);
        Assert.Equal([Next, Current, previous], current.Terms.Select(t => new AvailabilityTermKey(t.AcademicYear, t.Season)));
        Assert.Equal([true, true, false], current.Terms.Select(t => t.IsEditable));
        Assert.Equal([false, true, false], current.Terms.Select(t => t.IsCurrent));
        Assert.All(current.Terms, t => Assert.True(t.HasWindows));

        var old = (await client.GetFromJsonAsync<AvailabilityResponse>(
            $"/api/availability/me?academicYear={previous.AcademicYear}&season={previous.Season}", TestUsers.Json))!;
        Assert.False(old.IsEditable);
        Assert.Equal(DayOfWeek.Friday, Assert.Single(old.Windows).DayOfWeek);
    }

    [Fact]
    public async Task Past_and_far_future_terms_cannot_be_changed()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        var previous = AvailabilityTermRules.Previous(Current);
        var later = AvailabilityTermRules.Next(Next);

        foreach (var term in new[] { previous, later })
        {
            var put = await client.PutAsJsonAsync("/api/availability/me",
                new AvailabilityRequest(AllDay, term.AcademicYear, term.Season), TestUsers.Json);
            Assert.Equal(HttpStatusCode.BadRequest, put.StatusCode);
            var impact = await client.PostAsJsonAsync("/api/availability/me/impact",
                new AvailabilityRequest(AllDay, term.AcademicYear, term.Season), TestUsers.Json);
            Assert.Equal(HttpStatusCode.BadRequest, impact.StatusCode);
        }

        await using var db = fixture.CreateContext();
        Assert.Equal(1, await db.AdvisorAvailabilities.CountAsync(a =>
            a.AdvisorId == _seed.A1.Id && a.AcademicYear == previous.AcademicYear && a.Season == previous.Season));
    }

    [Theory]
    [InlineData("academicYear=2026-2027")]                        // dönem türü eksik
    [InlineData("season=Fall")]                                    // akademik yıl eksik
    [InlineData("academicYear=2026&season=Fall")]                  // biçim yanlış
    [InlineData("academicYear=2026-2028&season=Fall")]             // yıllar ardışık değil
    [InlineData("academicYear=2026-2027&season=Summer")]           // yaz okulu programı yok
    public async Task Invalid_term_is_rejected(string query)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        var response = await client.GetAsync($"/api/availability/me?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // --- Dilimler tarihin dönemine göre ---

    [Fact]
    public async Task Slots_follow_the_program_of_each_days_term()
    {
        var student = await TestUsers.ClientForAsync(fixture.Factory, Student);
        var nextWeek = AppointmentRules.WeekStart(NextStart.AddDays(7));     // tamamen sonraki dönemde

        // Sonraki dönemin programı yok: o hafta dilim yok
        Assert.Empty((await SlotsAsync(student, nextWeek)).Slots);

        var advisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        await advisor.PutAsJsonAsync("/api/availability/me", new AvailabilityRequest(
            [new(DayOfWeek.Tuesday, new TimeOnly(9, 0), new TimeOnly(10, 0))], Next.AcademicYear, Next.Season), TestUsers.Json);

        var slots = (await SlotsAsync(student, nextWeek)).Slots;
        Assert.Equal(3, slots.Count);
        Assert.All(slots, s => Assert.Equal(DayOfWeek.Tuesday, s.Date.DayOfWeek));

        // Sonraki dönemde, yalnızca güncel dönem programındaki bir saate talep reddedilir
        var monday = nextWeek;
        var request = new CreateAppointmentRequest(monday, new TimeOnly(10, 0), MeetingType.InPerson, MeetingTopic.AcademicStatus, null);
        var rejected = await student.PostAsJsonAsync("/api/appointments", request, TestUsers.Json);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);

        var tuesday = request with { Date = nextWeek.AddDays(1), StartTime = new TimeOnly(9, 20) };
        Assert.Equal(HttpStatusCode.Created, (await student.PostAsJsonAsync("/api/appointments", tuesday, TestUsers.Json)).StatusCode);
    }

    [Fact]
    public async Task Changing_next_terms_program_only_affects_appointments_in_that_term()
    {
        // Sonraki dönemin programı güncel dönemle aynı; bir randevu bu dönemde, biri sonraki dönemde
        await using (var db = fixture.CreateContext())
        {
            db.AdvisorAvailabilities.AddRange(AllDay.Select(w => new AdvisorAvailability
            {
                AdvisorId = _seed.A1.Id, AcademicYear = Next.AcademicYear, Season = Next.Season,
                DayOfWeek = w.DayOfWeek, StartTime = w.StartTime, EndTime = w.EndTime
            }));
            await db.SaveChangesAsync();
        }
        var inNext = await AddAppointmentAsync(AppointmentRules.WeekStart(NextStart.AddDays(7)).AddDays(2));     // çarşamba
        var inCurrent = await AddAppointmentAsync(Today.AddDays(1));
        var advisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        // Sonraki dönemde hiç saat yok: yalnızca o döneme düşen randevu etkilenir
        var response = await advisor.PostAsJsonAsync("/api/availability/me/impact",
            new AvailabilityRequest([], Next.AcademicYear, Next.Season), TestUsers.Json);
        var impact = (await response.Content.ReadFromJsonAsync<AvailabilityImpact>(TestUsers.Json))!;
        Assert.Equal([inNext], impact.OutsideAppointments.Select(a => a.Id));
        Assert.DoesNotContain(inCurrent, impact.OutsideAppointments.Select(a => a.Id));
    }

    // --- Bölüm başkanı ---

    [Fact]
    public async Task Department_head_sees_programs_of_active_advisors_in_own_department()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, DepartmentHead);

        var data = (await client.GetFromJsonAsync<DepartmentAvailability>("/api/department/availability", TestUsers.Json))!;

        Assert.Equal((Current.AcademicYear, Current.Season, "Bilgisayar Mühendisliği"), (data.AcademicYear, data.Season, data.DepartmentName));
        // Soyada göre: A1 (programı var), A2 (girilmemiş); pasif danışman ve diğer bölümün danışmanı yok
        Assert.Equal(["A1", "A2"], data.Advisors.Select(a => a.LastName));
        Assert.Equal(AllDay.Length, data.Advisors[0].Windows.Count);
        Assert.Equal(5 * 12 * 60, data.Advisors[0].WeeklyMinutes);
        Assert.Empty(data.Advisors[1].Windows);
        Assert.Equal(1, data.MissingCount);
        Assert.All(data.Terms, t => Assert.False(t.IsEditable));

        var next = (await client.GetFromJsonAsync<DepartmentAvailability>(
            $"/api/department/availability?academicYear={Next.AcademicYear}&season={Next.Season}", TestUsers.Json))!;
        Assert.Equal(2, next.MissingCount);
    }

    [Fact]
    public async Task Other_department_head_sees_only_own_department()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, OtherDepartmentHead);

        var data = (await client.GetFromJsonAsync<DepartmentAvailability>("/api/department/availability", TestUsers.Json))!;

        Assert.Equal("Elektrik Mühendisliği", data.DepartmentName);
        Assert.Equal(["E1"], data.Advisors.Select(a => a.LastName));
    }

    [Theory]
    [InlineData(AdvisorA1)]
    [InlineData(Student)]
    [InlineData("sistem.admin")]
    public async Task Only_department_head_gets_department_availability(string user)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, user);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/department/availability")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/department/availability/export?format=xlsx")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/department/availability/export?format=pdf")).StatusCode);
    }

    [Fact]
    public async Task Excel_export_has_windows_summary_and_info_and_is_audited()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, DepartmentHead);

        var response = await client.GetAsync("/api/department/availability/export?format=xlsx");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", response.Content.Headers.ContentType!.MediaType);
        var season = Current.Season == TermSeason.Fall ? "guz" : "bahar";
        Assert.Equal($"gorusme-saatleri-{Current.AcademicYear}-{season}.xlsx", response.Content.Headers.ContentDisposition!.FileNameStar);
        using var workbook = new XLWorkbook(await response.Content.ReadAsStreamAsync());
        Assert.Equal(["Görüşme saatleri", "Danışman özeti", "Bilgi"], workbook.Worksheets.Select(w => w.Name));

        var windows = workbook.Worksheet("Görüşme saatleri");
        Assert.Equal("Danışman", windows.Cell(1, 1).GetString());
        Assert.Equal(AllDay.Length + 1, windows.LastRowUsed()!.RowNumber());
        Assert.Equal("Pazartesi", windows.Cell(2, 3).GetString());
        Assert.Equal("08:00", windows.Cell(2, 4).GetString());
        // Süre Excel'de toplanabilen saat türünde ("[h]:mm" biçimli): ekranda 12:00
        Assert.Equal("[h]:mm", windows.Cell(2, 6).Style.NumberFormat.Format);
        Assert.Equal("12:00", windows.Cell(2, 6).GetFormattedString());

        var summary = workbook.Worksheet("Danışman özeti");
        Assert.Equal(["Girildi", "Girilmedi"], new[] { summary.Cell(2, 5).GetString(), summary.Cell(3, 5).GetString() });
        Assert.Equal("60:00", summary.Cell(2, 3).GetFormattedString());
        Assert.Equal(Current.Label, workbook.Worksheet("Bilgi").Cell(3, 2).GetString());

        await using var db = fixture.CreateContext();
        var log = await db.AuditLogs.SingleAsync(l => l.Action == AuditActions.DepartmentAvailabilityExported);
        Assert.Equal(_seed.Department.Id.ToString(), log.EntityId);
        Assert.Contains("xlsx", log.Details);
        Assert.Contains("2 danışman, 1 programı girilmemiş", log.Details);
    }

    [Fact]
    public async Task Pdf_export_is_a_pdf_file()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, DepartmentHead);

        var response = await client.GetAsync($"/api/department/availability/export?format=pdf&academicYear={Next.AcademicYear}&season={Next.Season}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType!.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF"u8.ToArray(), bytes[..4]);
        await using var db = fixture.CreateContext();
        Assert.Contains("pdf", (await db.AuditLogs.SingleAsync(l => l.Action == AuditActions.DepartmentAvailabilityExported)).Details);
    }

    [Fact]
    public async Task Unknown_export_format_is_rejected()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, DepartmentHead);

        var response = await client.GetAsync("/api/department/availability/export?format=docx");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // --- Yardımcılar ---

    private static async Task<AppointmentSlots> SlotsAsync(HttpClient client, DateOnly weekStart)
    {
        var response = await client.GetAsync($"/api/appointment-slots?weekStart={weekStart:yyyy-MM-dd}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AppointmentSlots>(TestUsers.Json))!;
    }

    /// <summary>Verilen günün 10:00'ında onaylı randevu (iş günü değilse sonraki iş günü).</summary>
    private async Task<int> AddAppointmentAsync(DateOnly date)
    {
        while (!AppointmentRules.IsWorkDay(date.DayOfWeek))
        {
            date = date.AddDays(1);
        }
        await using var db = fixture.CreateContext();
        var appointment = new Appointment
        {
            StudentId = _seed.Student.Id, AdvisorId = _seed.A1.Id, Date = date,
            StartTime = new TimeOnly(10, 0), EndTime = new TimeOnly(10, 20),
            RequestedDate = date, RequestedStartTime = new TimeOnly(10, 0),
            MeetingType = MeetingType.InPerson, Topic = MeetingTopic.AcademicStatus,
            Status = AppointmentStatus.Approved, CreatedAt = DateTime.UtcNow, RespondedAt = DateTime.UtcNow
        };
        db.Appointments.Add(appointment);
        await db.SaveChangesAsync();
        return appointment.Id;
    }

    private sealed record Seed(Department Department, Advisor A1, Advisor A2, Student Student);

    private async Task<Seed> SeedAsync()
    {
        await using var db = fixture.CreateContext();
        var bm = new Department { Code = "BM", Name = "Bilgisayar Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var em = new Department { Code = "EM", Name = "Elektrik Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        db.Terms.AddRange(
            new Term { AcademicYear = Current.AcademicYear, Season = Current.Season, StartDate = Today.AddDays(-60), EndDate = NextStart.AddDays(-1) },
            new Term { AcademicYear = Next.AcademicYear, Season = Next.Season, StartDate = NextStart, EndDate = NextStart.AddDays(120) });
        var a1 = TestData.Advisor("A1", bm);
        var a2 = TestData.Advisor("A2", bm);
        var inactive = TestData.Advisor("A0", bm);
        inactive.IsActive = false;
        var e1 = TestData.Advisor("E1", em);
        var student = TestData.Student(Student, bm);
        db.AddRange(a1, a2, inactive, e1, student);
        db.AdvisorAssignments.Add(TestData.Assignment(student, a1));

        AdvisorAvailability Row(Advisor advisor, AvailabilityTermKey term, AvailabilityWindow w) => new()
        {
            Advisor = advisor, AcademicYear = term.AcademicYear, Season = term.Season,
            DayOfWeek = w.DayOfWeek, StartTime = w.StartTime, EndTime = w.EndTime
        };
        // A1: güncel dönem her gün 08–20, geçen dönem yalnızca cuma; pasif danışman ve diğer bölümde de program var
        db.AdvisorAvailabilities.AddRange(AllDay.Select(w => Row(a1, Current, w)));
        db.AdvisorAvailabilities.Add(Row(a1, AvailabilityTermRules.Previous(Current), new(DayOfWeek.Friday, new TimeOnly(9, 0), new TimeOnly(10, 0))));
        db.AdvisorAvailabilities.AddRange(AllDay.Select(w => Row(inactive, Current, w)));
        db.AdvisorAvailabilities.AddRange(AllDay.Select(w => Row(e1, Current, w)));
        await db.SaveChangesAsync();

        await TestUsers.CreateAsync(fixture.Factory, AdvisorA1, Roles.Advisor, advisorId: a1.Id);
        await TestUsers.CreateAsync(fixture.Factory, AdvisorA2, Roles.Advisor, advisorId: a2.Id);
        await TestUsers.CreateAsync(fixture.Factory, Student, Roles.Student, studentId: student.Id);
        await TestUsers.CreateAsync(fixture.Factory, DepartmentHead, Roles.DepartmentAdmin, departmentId: bm.Id);
        await TestUsers.CreateAsync(fixture.Factory, OtherDepartmentHead, Roles.DepartmentAdmin, departmentId: em.Id);
        await TestUsers.CreateAsync(fixture.Factory, "sistem.admin", Roles.SystemAdmin);
        return new Seed(bm, a1, a2, student);
    }
}
