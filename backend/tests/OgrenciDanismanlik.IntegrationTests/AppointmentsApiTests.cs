using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.AdvisorAssignments;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Dashboard;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Auditing;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>Randevu sistemi API'si, yetki ve çakışma kuralları (rapor F9, Senaryo 3).</summary>
[Collection(DatabaseCollection.Name)]
public class AppointmentsApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string AdvisorA1 = "ayse.kaya";
    private const string AdvisorA2 = "veli.demir";
    private const string StudentMehmet = "220201034";
    private const string StudentElif = "230201012";
    private const string StudentNoAdvisor = "240201099";
    private const string SecretText = "GİZLİ-RANDEVU-AÇIKLAMASI";

    private static readonly DateOnly Today = TestClock.Today;

    /// <summary>Testlerde her an gelecekte dilim bulunsun diye A1 hafta içi her gün 08–20 arası müsait.</summary>
    private static readonly AvailabilityWindow[] AllDay = Enumerable.Range(1, 5)
        .Select(d => new AvailabilityWindow((DayOfWeek)d, new TimeOnly(8, 0), new TimeOnly(20, 0)))
        .ToArray();

    private static readonly IReadOnlyList<SlotTime> Future = FutureSlots();

    private Seed _seed = null!;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        _seed = await SeedAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // --- Müsaitlik ---

    [Fact]
    public async Task Advisor_replaces_weekly_availability()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA2);
        var empty = await client.GetFromJsonAsync<AvailabilityResponse>("/api/availability/me", TestUsers.Json);
        Assert.Empty(empty!.Windows);
        Assert.Equal(20, empty.SlotMinutes);

        var response = await client.PutAsJsonAsync("/api/availability/me", new AvailabilityRequest(
        [
            new(DayOfWeek.Wednesday, new TimeOnly(14, 0), new TimeOnly(15, 0)),
            new(DayOfWeek.Monday, new TimeOnly(10, 0), new TimeOnly(11, 0))
        ]), TestUsers.Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = (await response.Content.ReadFromJsonAsync<AvailabilityResponse>(TestUsers.Json))!;
        Assert.Equal([DayOfWeek.Monday, DayOfWeek.Wednesday], saved.Windows.Select(w => w.DayOfWeek));

        // Aynı liste yeniden gönderilince kayıtlara dokunulmaz (audit log'da silme yok)
        await client.PutAsJsonAsync("/api/availability/me", new AvailabilityRequest(saved.Windows), TestUsers.Json);
        await using var db = fixture.CreateContext();
        Assert.Equal(2, await db.AdvisorAvailabilities.CountAsync(a => a.AdvisorId == _seed.A2.Id));
        Assert.False(await db.AuditLogs.AnyAsync(l => l.EntityType == nameof(AdvisorAvailability) && l.Action == AuditActions.Deleted));
    }

    [Fact]
    public async Task Invalid_availability_is_rejected()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA2);

        var response = await client.PutAsJsonAsync("/api/availability/me", new AvailabilityRequest(
            [new(DayOfWeek.Saturday, new TimeOnly(10, 0), new TimeOnly(11, 0))]), TestUsers.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // --- Müsaitlik değişince dışarıda kalan randevular ---

    /// <summary>Future[0]'ın günü hariç hafta içi her gün 08–20: Future[0] günündeki randevular dışarıda kalır.</summary>
    private static AvailabilityWindow[] WithoutDayOf(SlotTime slot) => AllDay.Where(w => w.DayOfWeek != slot.Date.DayOfWeek).ToArray();

    /// <summary>
    /// Future[0]'ın düştüğü dönemin programını değiştiren istek (8.5): test günü dönem sınırına yakınsa da randevu
    /// doğru dönemde değerlendirilir. Bu testlerde OBİS dönemi yok; dönem ay kuralından gelir.
    /// </summary>
    private static AvailabilityRequest WithoutDayOfRequest(SlotTime slot)
    {
        var term = AvailabilityTermRules.ForDate(slot.Date, []);
        return new AvailabilityRequest(WithoutDayOf(slot), term.AcademicYear, term.Season);
    }

    private static SlotTime OtherDaySlot(SlotTime slot) => Future.First(s => s.Date.DayOfWeek != slot.Date.DayOfWeek);

    [Fact]
    public async Task Impact_lists_open_and_approved_appointments_left_outside_without_saving()
    {
        var approved = await AddAsync(_seed.Mehmet, Future[0], AppointmentStatus.Approved);
        var sameDay = Future.First(s => s.Date == Future[0].Date && s.StartTime != Future[0].StartTime);
        var pending = await AddAsync(_seed.Elif, sameDay, AppointmentStatus.Pending);
        await AddAsync(_seed.Elif, OtherDaySlot(Future[0]), AppointmentStatus.Approved);                   // içeride kalır
        await AddAsync(_seed.Mehmet, Future.Last(s => s.Date == Future[0].Date), AppointmentStatus.Cancelled);  // dilim tutmaz
        await AddAsync(_seed.Zeynep, Future[0], AppointmentStatus.Approved, advisor: _seed.A2);                // başka danışman
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        var request = WithoutDayOfRequest(Future[0]);
        var response = await client.PostAsJsonAsync("/api/availability/me/impact", request, TestUsers.Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var impact = (await response.Content.ReadFromJsonAsync<AvailabilityImpact>(TestUsers.Json))!;
        Assert.Equal([approved, pending], impact.OutsideAppointments.Select(a => a.Id));
        Assert.True(impact.OutsideAppointments.All(a => a.CanPropose));
        await using var db = fixture.CreateContext();
        Assert.Equal(AllDay.Length, await db.AdvisorAvailabilities.CountAsync(a => a.AdvisorId == _seed.A1.Id    // kaydedilmedi
            && a.AcademicYear == request.AcademicYear && a.Season == request.Season));
    }

    [Fact]
    public async Task Impact_validates_windows_and_is_only_for_advisors()
    {
        var advisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        var student = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);
        var request = new AvailabilityRequest([new(DayOfWeek.Saturday, new TimeOnly(10, 0), new TimeOnly(11, 0))]);

        Assert.Equal(HttpStatusCode.BadRequest, (await advisor.PostAsJsonAsync("/api/availability/me/impact", request, TestUsers.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await student.PostAsJsonAsync("/api/availability/me/impact", new AvailabilityRequest(AllDay), TestUsers.Json)).StatusCode);
    }

    [Fact]
    public async Task After_saving_outside_appointments_are_kept_listed_and_approved_one_can_get_a_new_time()
    {
        var approved = await AddAsync(_seed.Mehmet, Future[0], AppointmentStatus.Approved);
        var inside = await AddAsync(_seed.Elif, OtherDaySlot(Future[0]), AppointmentStatus.Approved);
        var advisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        // Müsaitlik içindeyken onaylı randevuya saat önerilemez
        var early = await advisor.PostAsJsonAsync($"/api/appointments/{approved}/propose",
            new ProposeAppointmentRequest(Future[3].Date, Future[3].StartTime, "Saat değişti"), TestUsers.Json);
        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);

        await advisor.PutAsJsonAsync("/api/availability/me", WithoutDayOfRequest(Future[0]), TestUsers.Json);

        var outside = await advisor.GetFromJsonAsync<PagedResult<AppointmentItem>>("/api/appointments?view=OutsideAvailability", TestUsers.Json);
        var item = Assert.Single(outside!.Items);
        Assert.Equal(approved, item.Id);
        Assert.Equal(AppointmentStatus.Approved, item.Status);                          // silinmedi, iptal edilmedi
        Assert.True(item.CanPropose && item.CanCancel);

        // Yeni saat: müsait günlerde, içeride kalan randevununkinden farklı bir dilim
        var target = Future.Where(s => s.Date.DayOfWeek != Future[0].Date.DayOfWeek).Skip(1).First();
        var withoutNote = await advisor.PostAsJsonAsync($"/api/appointments/{approved}/propose",
            new ProposeAppointmentRequest(target.Date, target.StartTime, null), TestUsers.Json);
        Assert.Equal(HttpStatusCode.BadRequest, withoutNote.StatusCode);

        var proposed = await advisor.PostAsJsonAsync($"/api/appointments/{approved}/propose",
            new ProposeAppointmentRequest(target.Date, target.StartTime, "Müsait saatlerim değişti"), TestUsers.Json);
        Assert.Equal(HttpStatusCode.OK, proposed.StatusCode);
        var result = (await proposed.Content.ReadFromJsonAsync<AppointmentItem>(TestUsers.Json))!;
        Assert.Equal(AppointmentStatus.Proposed, result.Status);
        Assert.Equal(target.Date, result.Date);

        var after = await advisor.GetFromJsonAsync<PagedResult<AppointmentItem>>("/api/appointments?view=OutsideAvailability", TestUsers.Json);
        Assert.Empty(after!.Items);
        await using var db = fixture.CreateContext();
        Assert.True(await db.Notifications.AnyAsync(n => n.Type == NotificationType.AppointmentProposed));
        Assert.Equal(AppointmentStatus.Approved, (await db.Appointments.SingleAsync(a => a.Id == inside)).Status);
    }

    [Fact]
    public async Task Outside_availability_view_is_only_for_advisors()
    {
        var student = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);

        var response = await student.GetAsync("/api/appointments?view=OutsideAvailability");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData(StudentMehmet)]
    [InlineData("bolum.admin")]
    [InlineData("sistem.admin")]
    public async Task Only_advisors_manage_availability(string userName)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, userName);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/availability/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PutAsJsonAsync("/api/availability/me", new AvailabilityRequest([]), TestUsers.Json)).StatusCode);
    }

    // --- Dilimler ---

    [Fact]
    public async Task Student_sees_own_advisors_slots_with_taken_ones_marked()
    {
        await AddAsync(_seed.Elif, Future[0], AppointmentStatus.Pending);
        var client = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);

        var slots = await GetSlotsAsync(client, Future[0].Date);

        Assert.Equal("A1", slots.Advisor!.LastName);
        Assert.Equal("Mühendislik Fakültesi", slots.Advisor.FacultyName);
        Assert.True(slots.CanRequest);
        Assert.Equal(AppointmentRules.WeekStart(Future[0].Date), slots.WeekStart);
        Assert.Equal(SlotState.Taken, slots.Slots.Single(s => s.Date == Future[0].Date && s.StartTime == Future[0].StartTime).State);
        Assert.Equal(SlotState.Available, slots.Slots.Single(s => s.Date == Future[1].Date && s.StartTime == Future[1].StartTime).State);
        // Bu hafta 8–20 arası her gün 36 dilim; ufkun dışındaki günler gösterilmez
        Assert.All(slots.Slots, s => Assert.True(s.Date <= Today.AddDays(28)));
    }

    [Fact]
    public async Task Week_outside_booking_range_is_clamped()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);

        var past = await GetSlotsAsync(client, Today.AddDays(-30));
        var far = await GetSlotsAsync(client, Today.AddDays(90));

        Assert.Equal(AppointmentRules.WeekStart(Today), past.WeekStart);
        Assert.Equal(past.FirstWeekStart, past.WeekStart);
        Assert.Equal(far.LastWeekStart, far.WeekStart);
    }

    [Fact]
    public async Task Default_week_skips_to_next_week_when_this_week_is_over()
    {
        // Yalnızca pazartesi 08:00–08:20 müsait: bugün pazartesi 08:00'den sonraysa bu hafta biter, sonraki hafta açılır
        await using (var db = fixture.CreateContext())
        {
            await db.AdvisorAvailabilities.Where(a => a.AdvisorId == _seed.A1.Id).ExecuteDeleteAsync();
            db.AdvisorAvailabilities.AddRange(TestData.Availability(_seed.A1,
                [new AvailabilityWindow(DayOfWeek.Monday, new TimeOnly(8, 0), new TimeOnly(8, 20))]));
            await db.SaveChangesAsync();
        }
        var client = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);

        var slots = await GetSlotsAsync(client, null);

        var thisWeek = AppointmentRules.WeekStart(Today);
        var mondaySlotPassed = TestClock.LocalNow >= thisWeek.ToDateTime(new TimeOnly(8, 0));
        Assert.Equal(mondaySlotPassed ? thisWeek.AddDays(7) : thisWeek, slots.WeekStart);
        Assert.Equal(SlotState.Available, Assert.Single(slots.Slots).State);
    }

    [Fact]
    public async Task Student_without_advisor_gets_no_slots_and_cannot_request()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, StudentNoAdvisor);

        var slots = await GetSlotsAsync(client, null);
        var response = await client.PostAsJsonAsync("/api/appointments", Request(Future[0]), TestUsers.Json);

        Assert.Null(slots.Advisor);
        Assert.Empty(slots.Slots);
        Assert.False(slots.CanRequest);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // --- Talep ---

    [Fact]
    public async Task Student_requests_slot_from_active_advisor()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);

        // İstemci başka bir danışman gönderse bile yok sayılır; danışman aktif atamadan gelir
        var response = await client.PostAsJsonAsync("/api/appointments", new
        {
            date = Future[0].Date, startTime = Future[0].StartTime, meetingType = "Online", topic = "CourseSelection",
            description = "  Ders seçimi  ", advisorId = _seed.A2.Id
        }, TestUsers.Json);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var item = (await response.Content.ReadFromJsonAsync<AppointmentItem>(TestUsers.Json))!;
        Assert.Equal($"/api/appointments/{item.Id}", response.Headers.Location!.OriginalString);
        Assert.Equal(AppointmentStatus.Pending, item.Status);
        Assert.Equal(Future[0].EndTime, item.EndTime);
        Assert.Equal("Ders seçimi", item.Description);
        Assert.Equal("Dr. Öğr. Üyesi Test A1", item.AdvisorName);
        Assert.False(item.TimeChanged);
        Assert.True(item.CanCancel);
        Assert.False(item.CanApprove);

        await using var db = fixture.CreateContext();
        Assert.Equal(_seed.A1.Id, (await db.Appointments.SingleAsync()).AdvisorId);
    }

    [Fact]
    public async Task Taken_slot_returns_409()
    {
        await AddAsync(_seed.Elif, Future[0], AppointmentStatus.Approved);
        var client = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);

        var response = await client.PostAsJsonAsync("/api/appointments", Request(Future[0]), TestUsers.Json);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Rejected_or_cancelled_appointment_frees_the_slot()
    {
        await AddAsync(_seed.Elif, Future[0], AppointmentStatus.Rejected);
        await AddAsync(_seed.Elif, Future[0], AppointmentStatus.Cancelled);
        var client = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);

        var response = await client.PostAsJsonAsync("/api/appointments", Request(Future[0]), TestUsers.Json);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Slot_outside_availability_or_in_the_past_is_rejected()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);
        var offGrid = Request(Future[0]) with { StartTime = Future[0].StartTime.AddMinutes(10) };
        var saturday = Request(Future[0]) with { Date = AppointmentRules.WeekStart(Future[0].Date).AddDays(5) };
        var past = Request(Future[0]) with { Date = Today.AddDays(-7) };

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/appointments", offGrid, TestUsers.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/appointments", saturday, TestUsers.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/appointments", past, TestUsers.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/appointments",
            Request(Future[0]) with { MeetingType = MeetingType.Phone }, TestUsers.Json)).StatusCode);
    }

    [Fact]
    public async Task Student_can_have_at_most_two_open_requests()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);
        var first = await CreateAsync(client, Future[0]);
        await AddAsync(_seed.Mehmet, Future[1], AppointmentStatus.Proposed);
        // Onaylı randevu ve süresi dolmuş talep sınıra sayılmaz
        await AddAsync(_seed.Mehmet, Future[2], AppointmentStatus.Approved);
        await AddAsync(_seed.Mehmet, PastSlot(daysAgo: 2), AppointmentStatus.Pending);

        var third = await client.PostAsJsonAsync("/api/appointments", Request(Future[3]), TestUsers.Json);
        Assert.Equal(HttpStatusCode.BadRequest, third.StatusCode);
        Assert.False((await GetSlotsAsync(client, Future[3].Date)).CanRequest);

        // Biri iptal edilince yeni talep açılabilir
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(client, first.Id, "cancel")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/appointments", Request(Future[3]), TestUsers.Json)).StatusCode);
    }

    [Fact]
    public async Task Database_rejects_two_slot_holding_appointments_at_same_time()
    {
        await AddAsync(_seed.Mehmet, Future[0], AppointmentStatus.Pending);

        // Uygulamadaki kontrol yarışta atlansa bile unique index ikinci kaydı reddeder
        await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(_seed.Elif, Future[0], AppointmentStatus.Approved));
    }

    [Fact]
    public async Task Other_topic_requires_a_title_which_is_shown_and_audited_masked()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);
        object Body(string topic, string? title) => new
        {
            date = Future[0].Date, startTime = Future[0].StartTime, meetingType = "Online", topic, topicTitle = title
        };

        var missing = await client.PostAsJsonAsync("/api/appointments", Body("Other", "   "), TestUsers.Json);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal("\"Diğer\" konusu için konu başlığını yazın.", (await missing.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);

        var response = await client.PostAsJsonAsync("/api/appointments", Body("Other", $"  {SecretText}  "), TestUsers.Json);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var item = (await response.Content.ReadFromJsonAsync<AppointmentItem>(TestUsers.Json))!;
        Assert.Equal(MeetingTopic.Other, item.Topic);
        Assert.Equal(SecretText, item.TopicTitle);

        // Danışman listesinde de başlık görünür
        var advisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        var pending = await GetListAsync(advisor, "/api/appointments?view=Pending");
        Assert.Equal(SecretText, Assert.Single(pending.Items).TopicTitle);

        // Başka konuda gönderilen başlık kaydedilmez
        var career = await client.PostAsJsonAsync("/api/appointments",
            new { date = Future[1].Date, startTime = Future[1].StartTime, meetingType = "Online", topic = "Career", topicTitle = "Yok sayılır" },
            TestUsers.Json);
        Assert.Equal(HttpStatusCode.Created, career.StatusCode);
        Assert.Null((await career.Content.ReadFromJsonAsync<AppointmentItem>(TestUsers.Json))!.TopicTitle);

        await using var db = fixture.CreateContext();
        Assert.False(await db.AuditLogs.AnyAsync(l => l.Details!.Contains(SecretText)));
    }

    [Fact]
    public async Task Description_is_audited_masked()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);

        var item = await CreateAsync(client, Future[0], SecretText);

        await using var db = fixture.CreateContext();
        var log = await db.AuditLogs.SingleAsync(l => l.EntityType == nameof(Appointment) && l.Action == AuditActions.Created);
        Assert.Equal(item.Id.ToString(), log.EntityId);
        Assert.Contains($"\"Description\":\"{AuditSaveChangesInterceptor.MaskedValue}\"", log.Details);
        Assert.Contains("\"Status\":\"Pending\"", log.Details);
        Assert.DoesNotContain("RowVersion", log.Details);
        Assert.False(await db.AuditLogs.AnyAsync(l => l.Details!.Contains(SecretText)));
    }

    // --- Görme yetkisi ---

    [Fact]
    public async Task Student_sees_only_own_appointments()
    {
        var own = await AddAsync(_seed.Mehmet, Future[0], AppointmentStatus.Pending);
        var other = await AddAsync(_seed.Elif, Future[1], AppointmentStatus.Pending);
        var client = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);

        var list = await GetListAsync(client, "/api/appointments");

        Assert.Equal([own], list.Items.Select(i => i.Id));
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(client, other, "cancel")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(client, other, "accept")).StatusCode);
    }

    [Fact]
    public async Task Advisor_sees_only_own_active_students_appointments()
    {
        var mehmet = await AddAsync(_seed.Mehmet, Future[0], AppointmentStatus.Pending);
        var zeynep = await AddAsync(_seed.Zeynep, Future[1], AppointmentStatus.Pending, advisor: _seed.A2);
        var a1 = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        var a2 = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA2);

        Assert.Equal([mehmet], (await GetListAsync(a1, "/api/appointments?view=Pending")).Items.Select(i => i.Id));
        Assert.Equal([zeynep], (await GetListAsync(a2, "/api/appointments?view=Pending")).Items.Select(i => i.Id));
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(a2, mehmet, "approve")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await a2.GetAsync($"/api/appointments?studentId={_seed.Mehmet.Id}")).StatusCode);
    }

    /// <summary>
    /// Başka danışmanın öğrencisinin randevusunda hiçbir danışman işlemi yapılamaz. Randevu, kendi danışmanı (A1) için
    /// işlemin geçerli olacağı durumda ve gövde geçerli olarak hazırlanır; böylece 403'ün nedeni yalnızca yetkidir.
    /// </summary>
    [Theory]
    [InlineData("reject", AppointmentStatus.Pending, false)]
    [InlineData("propose", AppointmentStatus.Pending, false)]
    [InlineData("cancel", AppointmentStatus.Approved, false)]
    [InlineData("complete", AppointmentStatus.Approved, true)]
    [InlineData("no-show", AppointmentStatus.Approved, true)]
    public async Task Other_advisor_cannot_act_on_appointment(string action, AppointmentStatus status, bool started)
    {
        var id = await AddAsync(_seed.Mehmet, started ? PastSlot(daysAgo: 1) : Future[0], status);
        var a2 = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA2);
        object body = action == "propose"
            ? new ProposeAppointmentRequest(Future[1].Date, Future[1].StartTime, "Bu saat uygun mu?")
            : new AppointmentNoteRequest("Açıklama");

        var response = await a2.PostAsJsonAsync($"/api/appointments/{id}/{action}", body, TestUsers.Json);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await using var db = fixture.CreateContext();
        var unchanged = await db.Appointments.AsNoTracking().SingleAsync(a => a.Id == id);
        Assert.Equal(status, unchanged.Status);
        Assert.Null(unchanged.ResponseNote);
        Assert.False(await db.Notifications.AnyAsync(n => n.RelatedStudentId == _seed.Mehmet.Id));
    }

    [Fact]
    public async Task Former_advisor_loses_access_to_old_appointments()
    {
        // Elif'in eski danışmanı A1'di; şimdi A2'ye atanmış ama eski randevu kaydı A1'e ait
        var appointmentId = await AddAsync(_seed.Elif, Future[0], AppointmentStatus.Pending);
        await using (var db = fixture.CreateContext())
        {
            var current = await db.AdvisorAssignments.SingleAsync(a => a.StudentId == _seed.Elif.Id && a.EndDate == null);
            current.EndDate = Today;
            await db.SaveChangesAsync();
            db.AdvisorAssignments.Add(new AdvisorAssignment
            {
                StudentId = _seed.Elif.Id, AdvisorId = _seed.A2.Id, StartDate = Today, Source = AssignmentSource.Obis
            });
            await db.SaveChangesAsync();
        }
        var a1 = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        var a2 = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA2);

        Assert.Empty((await GetListAsync(a1, "/api/appointments")).Items);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(a1, appointmentId, "approve")).StatusCode);
        // Yeni danışman da başkasına ait eski talebi görmez ve yanıtlayamaz
        Assert.Empty((await GetListAsync(a2, "/api/appointments")).Items);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(a2, appointmentId, "approve")).StatusCode);
    }

    [Fact]
    public async Task Reassignment_cancels_open_appointments_with_former_advisor()
    {
        var pending = await AddAsync(_seed.Elif, Future[0], AppointmentStatus.Pending);
        var approved = await AddAsync(_seed.Elif, Future[1], AppointmentStatus.Approved);
        var completed = await AddAsync(_seed.Elif, PastSlot(daysAgo: 3), AppointmentStatus.Completed);
        var untouched = await AddAsync(_seed.Mehmet, Future[2], AppointmentStatus.Approved);

        // Danışman değişikliği OBİS senkronizasyonuyla gelir (6.2)
        await TestObis.ReassignAsync(fixture.Factory, [_seed.Elif.Id], _seed.A2.Id);

        await using var db = fixture.CreateContext();
        var byId = await db.Appointments.ToDictionaryAsync(a => a.Id);
        Assert.Equal(AppointmentStatus.Cancelled, byId[pending].Status);
        Assert.Equal(AppointmentStatus.Cancelled, byId[approved].Status);
        Assert.Equal(AppointmentQueries.SystemActor, byId[approved].CancelledByRole);
        Assert.Equal(AppointmentStatus.Completed, byId[completed].Status);
        Assert.Equal(AppointmentStatus.Approved, byId[untouched].Status);
    }

    [Theory]
    [InlineData("bolum.admin")]
    [InlineData("sistem.admin")]
    public async Task Admins_have_no_access_to_appointments(string userName)
    {
        var id = await AddAsync(_seed.Mehmet, Future[0], AppointmentStatus.Pending);
        var client = await TestUsers.ClientForAsync(fixture.Factory, userName);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/appointments")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/appointment-slots")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/appointments", Request(Future[1]), TestUsers.Json)).StatusCode);
        foreach (var action in new[] { "approve", "reject", "propose", "accept", "cancel", "complete", "no-show" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(client, id, action)).StatusCode);
        }
    }

    [Fact]
    public async Task Department_admin_sees_a_department_students_appointments_read_only()
    {
        await AddAsync(_seed.Mehmet, Future[0], AppointmentStatus.Pending);
        await AddAsync(_seed.Zeynep, Future[1], AppointmentStatus.Approved, advisor: _seed.A2);
        var client = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");

        var mehmet = await GetListAsync(client, $"/api/appointments?studentId={_seed.Mehmet.Id}");
        var item = Assert.Single(mehmet.Items);
        Assert.False(item.CanApprove || item.CanReject || item.CanPropose || item.CanAccept || item.CanCancel || item.CanMarkOutcome);
        Assert.Single((await GetListAsync(client, $"/api/appointments?studentId={_seed.Zeynep.Id}")).Items);
    }

    // --- Yanıtlar ve durum geçişleri ---

    [Fact]
    public async Task Advisor_approves_and_student_cannot()
    {
        var id = await AddAsync(_seed.Mehmet, Future[0], AppointmentStatus.Pending);
        var student = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);
        var advisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(student, id, "approve")).StatusCode);
        var response = await PostAsync(advisor, id, "approve");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var item = (await response.Content.ReadFromJsonAsync<AppointmentItem>(TestUsers.Json))!;
        Assert.Equal(AppointmentStatus.Approved, item.Status);
        Assert.NotNull(item.RespondedAt);
        Assert.True(item.CanCancel);
        Assert.False(item.CanMarkOutcome);
        // İkinci kez onay geçersiz geçiştir
        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(advisor, id, "approve")).StatusCode);
    }

    [Fact]
    public async Task Propose_moves_slot_and_student_accepts()
    {
        var id = await AddAsync(_seed.Mehmet, Future[0], AppointmentStatus.Pending);
        var advisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        var student = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);

        var proposed = await advisor.PostAsJsonAsync($"/api/appointments/{id}/propose",
            new ProposeAppointmentRequest(Future[5].Date, Future[5].StartTime, "Bu saat uygun mu?"), TestUsers.Json);

        Assert.Equal(HttpStatusCode.OK, proposed.StatusCode);
        var item = (await proposed.Content.ReadFromJsonAsync<AppointmentItem>(TestUsers.Json))!;
        Assert.Equal(AppointmentStatus.Proposed, item.Status);
        Assert.True(item.TimeChanged);
        Assert.Equal(Future[0].Date, item.RequestedDate);
        Assert.Equal(Future[0].StartTime, item.RequestedStartTime);
        Assert.Equal("Bu saat uygun mu?", item.ResponseNote);

        // Danışman öğrenci adına kabul edemez; öğrenci kabul eder
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(advisor, id, "accept")).StatusCode);
        var accepted = await PostAsync(student, id, "accept");
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal(AppointmentStatus.Approved, (await accepted.Content.ReadFromJsonAsync<AppointmentItem>(TestUsers.Json))!.Status);

        // İlk istenen saat boşaldı; önerilen saat dolu
        var elif = await TestUsers.ClientForAsync(fixture.Factory, StudentElif);
        Assert.Equal(HttpStatusCode.Created, (await elif.PostAsJsonAsync("/api/appointments", Request(Future[0]), TestUsers.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await elif.PostAsJsonAsync("/api/appointments", Request(Future[5]), TestUsers.Json)).StatusCode);
    }

    [Fact]
    public async Task Propose_to_taken_or_unavailable_slot_is_rejected()
    {
        var id = await AddAsync(_seed.Mehmet, Future[0], AppointmentStatus.Pending);
        await AddAsync(_seed.Elif, Future[1], AppointmentStatus.Approved);
        var advisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        var taken = await advisor.PostAsJsonAsync($"/api/appointments/{id}/propose",
            new ProposeAppointmentRequest(Future[1].Date, Future[1].StartTime, null), TestUsers.Json);
        var weekend = await advisor.PostAsJsonAsync($"/api/appointments/{id}/propose",
            new ProposeAppointmentRequest(AppointmentRules.WeekStart(Future[0].Date).AddDays(6), new TimeOnly(10, 0), null), TestUsers.Json);

        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, weekend.StatusCode);
    }

    [Fact]
    public async Task Reject_with_reason()
    {
        var id = await AddAsync(_seed.Mehmet, Future[0], AppointmentStatus.Pending);
        var advisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        var response = await advisor.PostAsJsonAsync($"/api/appointments/{id}/reject", new AppointmentNoteRequest("O gün izinliyim."), TestUsers.Json);

        var item = (await response.Content.ReadFromJsonAsync<AppointmentItem>(TestUsers.Json))!;
        Assert.Equal(AppointmentStatus.Rejected, item.Status);
        Assert.Equal("O gün izinliyim.", item.ResponseNote);
    }

    [Fact]
    public async Task Advisor_cancel_requires_reason()
    {
        var id = await AddAsync(_seed.Mehmet, Future[0], AppointmentStatus.Approved);
        var advisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(advisor, id, "cancel")).StatusCode);
        var response = await advisor.PostAsJsonAsync($"/api/appointments/{id}/cancel", new AppointmentNoteRequest("Toplantı çıktı."), TestUsers.Json);

        var item = (await response.Content.ReadFromJsonAsync<AppointmentItem>(TestUsers.Json))!;
        Assert.Equal(AppointmentStatus.Cancelled, item.Status);
        Assert.Equal(Roles.Advisor, item.CancelledByRole);
    }

    [Fact]
    public async Task Outcome_can_only_be_marked_after_start()
    {
        var upcoming = await AddAsync(_seed.Mehmet, Future[0], AppointmentStatus.Approved);
        var started = await AddAsync(_seed.Mehmet, PastSlot(daysAgo: 1), AppointmentStatus.Approved);
        var advisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(advisor, upcoming, "complete")).StatusCode);

        var outcome = await GetListAsync(advisor, "/api/appointments?view=Outcome");
        var awaiting = Assert.Single(outcome.Items);
        Assert.Equal(started, awaiting.Id);
        Assert.Equal(EffectiveAppointmentStatus.AwaitingOutcome, awaiting.EffectiveStatus);
        Assert.True(awaiting.CanMarkOutcome);

        var completed = await PostAsync(advisor, started, "complete");
        Assert.Equal(AppointmentStatus.Completed, (await completed.Content.ReadFromJsonAsync<AppointmentItem>(TestUsers.Json))!.Status);
        // Yanlış işaret düzeltilebilir
        var noShow = await PostAsync(advisor, started, "no-show");
        Assert.Equal(AppointmentStatus.NoShow, (await noShow.Content.ReadFromJsonAsync<AppointmentItem>(TestUsers.Json))!.Status);
        // Öğrenci başlamış randevuyu iptal edemez
        var student = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);
        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(student, started, "cancel")).StatusCode);
    }

    [Fact]
    public async Task Expired_request_cannot_be_approved_and_is_listed_as_past()
    {
        var expired = await AddAsync(_seed.Mehmet, PastSlot(daysAgo: 1), AppointmentStatus.Pending);
        var advisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(advisor, expired, "approve")).StatusCode);
        Assert.Empty((await GetListAsync(advisor, "/api/appointments?view=Pending")).Items);
        var past = Assert.Single((await GetListAsync(advisor, "/api/appointments?view=Past")).Items);
        Assert.Equal(EffectiveAppointmentStatus.Expired, past.EffectiveStatus);
    }

    [Fact]
    public async Task Lists_are_paged_and_ordered()
    {
        await AddAsync(_seed.Mehmet, Future[2], AppointmentStatus.Approved);
        await AddAsync(_seed.Mehmet, Future[0], AppointmentStatus.Approved);
        await AddAsync(_seed.Mehmet, Future[1], AppointmentStatus.Approved);
        var advisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        var page = await GetListAsync(advisor, "/api/appointments?view=Upcoming&page=2&pageSize=2");

        Assert.Equal(3, page.TotalCount);
        Assert.Equal(Future[2].StartTime, Assert.Single(page.Items).StartTime);
    }

    [Fact]
    public async Task List_is_filtered_by_date_range_with_correct_total()
    {
        var today = await AddAsync(_seed.Mehmet, PastSlot(daysAgo: 0), AppointmentStatus.Completed);
        var weekAgo = await AddAsync(_seed.Mehmet, PastSlot(daysAgo: 7), AppointmentStatus.Completed);
        await AddAsync(_seed.Mehmet, PastSlot(daysAgo: 8), AppointmentStatus.Completed);   // aralık dışı
        // Aralık dışı (gelecek). Future[0] değil: hafta içi akşamdan önce ilk gelecek dilim bugüne düşer ve aralığa girer
        await AddAsync(_seed.Mehmet, Future.First(s => s.Date > Today), AppointmentStatus.Approved);
        var advisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        var from = Today.AddDays(-7).ToString("yyyy-MM-dd");
        var to = Today.ToString("yyyy-MM-dd");

        // "Son 7 gün": iki uç dahil, toplam sayı da süzülmüş kayıtlara göre
        var range = await GetListAsync(advisor, $"/api/appointments?studentId={_seed.Mehmet.Id}&from={from}&to={to}");
        Assert.Equal(2, range.TotalCount);
        Assert.Equal([today, weekAgo], range.Items.Select(i => i.Id));

        // Yalnızca başlangıç verilirse o günden sonrakiler (gelecek dahil) gelir
        Assert.Equal(3, (await GetListAsync(advisor, $"/api/appointments?studentId={_seed.Mehmet.Id}&from={from}")).TotalCount);

        // Ters aralık geçersiz
        var reversed = await advisor.GetAsync($"/api/appointments?studentId={_seed.Mehmet.Id}&from={to}&to={from}");
        Assert.Equal(HttpStatusCode.BadRequest, reversed.StatusCode);
    }

    [Fact]
    public async Task Date_filter_does_not_widen_access()
    {
        await AddAsync(_seed.Zeynep, PastSlot(daysAgo: 1), AppointmentStatus.Completed, advisor: _seed.A2);
        var advisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        var from = Today.AddDays(-7).ToString("yyyy-MM-dd");

        // Başka danışmanın öğrencisi tarih filtresiyle de görülemez
        var other = await advisor.GetAsync($"/api/appointments?studentId={_seed.Zeynep.Id}&from={from}");
        Assert.Equal(HttpStatusCode.Forbidden, other.StatusCode);
        Assert.Empty((await GetListAsync(advisor, $"/api/appointments?from={from}")).Items);
    }

    // --- Panel ---

    [Fact]
    public async Task Dashboard_shows_pending_requests_and_upcoming_appointments()
    {
        await AddAsync(_seed.Mehmet, Future[1], AppointmentStatus.Pending, createdAt: DateTime.UtcNow.AddDays(-2));
        await AddAsync(_seed.Elif, Future[0], AppointmentStatus.Pending, createdAt: DateTime.UtcNow.AddDays(-1));
        await AddAsync(_seed.Mehmet, PastSlot(daysAgo: 1), AppointmentStatus.Pending);       // süresi doldu, sayılmaz
        await AddAsync(_seed.Elif, Future[3], AppointmentStatus.Approved);
        await AddAsync(_seed.Mehmet, Future[2], AppointmentStatus.Approved);
        await AddAsync(_seed.Zeynep, Future[4], AppointmentStatus.Pending, advisor: _seed.A2);  // başka danışman
        var advisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        var dashboard = (await advisor.GetFromJsonAsync<AdvisorDashboard>("/api/advisor/dashboard", TestUsers.Json))!;

        Assert.Equal(2, dashboard.PendingRequestCount);
        Assert.Equal([_seed.Mehmet.Id, _seed.Elif.Id], dashboard.PendingRequests.Select(p => p.StudentId)); // en eskisi önce
        Assert.True(dashboard.OldestPendingCreatedAt < DateTime.UtcNow.AddDays(-1.5));
        Assert.Equal(2, dashboard.UpcomingCount);
        Assert.Equal([Future[2].StartTime, Future[3].StartTime], dashboard.UpcomingAppointments.Select(a => a.StartTime));
    }

    // --- Yardımcılar ---

    private static IReadOnlyList<SlotTime> FutureSlots()
    {
        var now = TestClock.LocalNow;
        var week = AppointmentRules.WeekStart(DateOnly.FromDateTime(now));
        return Enumerable.Range(0, 3)
            .SelectMany(i => AppointmentRules.GenerateSlots(AllDay, week.AddDays(7 * i), 20))
            .Where(s => s.Start > now.AddHours(1) && s.Date <= DateOnly.FromDateTime(now).AddDays(20))
            .ToList();
    }

    // ---- Salı revizyonu, madde 3: zorunlu onay / saat değişikliği kutusu ----

    private const string AcknowledgementsUrl = "/api/appointments/acknowledgements";

    [Fact]
    public async Task Student_must_acknowledge_an_approved_appointment_once()
    {
        var student = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);
        var advisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        var created = await CreateAsync(student, Future[0]);
        Assert.Empty((await student.GetFromJsonAsync<List<AppointmentAcknowledgementItem>>(AcknowledgementsUrl, TestUsers.Json))!);

        Assert.Equal(HttpStatusCode.OK, (await PostAsync(advisor, created.Id, "approve")).StatusCode);

        var pending = Assert.Single((await student.GetFromJsonAsync<List<AppointmentAcknowledgementItem>>(AcknowledgementsUrl, TestUsers.Json))!);
        Assert.Equal((created.Id, AppointmentAcknowledgementKind.Approved), (pending.Id, pending.Kind));
        Assert.Equal((Future[0].Date, Future[0].StartTime), (pending.Date, pending.StartTime));
        Assert.Null(pending.PreviousDate);

        // Başka öğrenci onaylayamaz (varlığı da söylenmez); danışman bu uçları kullanamaz
        var elif = await TestUsers.ClientForAsync(fixture.Factory, StudentElif);
        Assert.Equal(HttpStatusCode.NotFound, (await AcknowledgeAsync(elif, created.Id, Future[0])).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await advisor.GetAsync(AcknowledgementsUrl)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await AcknowledgeAsync(student, created.Id, Future[0])).StatusCode);
        Assert.Empty((await student.GetFromJsonAsync<List<AppointmentAcknowledgementItem>>(AcknowledgementsUrl, TestUsers.Json))!);
    }

    [Fact]
    public async Task Acknowledging_a_time_that_changed_again_meanwhile_is_rejected()
    {
        var student = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);
        var advisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        var created = await CreateAsync(student, Future[0]);

        // Öğrencinin kutusunda ilk öneri (Future[1]) açıkken danışman yeniden saat önerir (Future[2])
        await ProposeAsync(advisor, created.Id, Future[1]);
        await ProposeAsync(advisor, created.Id, Future[2]);

        var stale = await AcknowledgeAsync(student, created.Id, Future[1]);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        var pending = Assert.Single((await student.GetFromJsonAsync<List<AppointmentAcknowledgementItem>>(AcknowledgementsUrl, TestUsers.Json))!);
        Assert.Equal((Future[2].Date, Future[2].StartTime), (pending.Date, pending.StartTime));

        Assert.Equal(HttpStatusCode.NoContent, (await AcknowledgeAsync(student, created.Id, Future[2])).StatusCode);
        Assert.Empty((await student.GetFromJsonAsync<List<AppointmentAcknowledgementItem>>(AcknowledgementsUrl, TestUsers.Json))!);
    }

    private static async Task ProposeAsync(HttpClient advisor, int id, SlotTime slot)
    {
        var response = await advisor.PostAsJsonAsync($"/api/appointments/{id}/propose",
            new ProposeAppointmentRequest(slot.Date, slot.StartTime, null), TestUsers.Json);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static Task<HttpResponseMessage> AcknowledgeAsync(HttpClient student, int id, SlotTime seen) =>
        student.PostAsJsonAsync($"/api/appointments/{id}/acknowledge",
            new AcknowledgeAppointmentRequest(seen.Date, seen.StartTime), TestUsers.Json);

    [Fact]
    public async Task Time_change_shows_old_and_new_time_until_acknowledged_or_accepted()
    {
        var student = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);
        var advisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        var created = await CreateAsync(student, Future[0]);

        var proposed = await advisor.PostAsJsonAsync($"/api/appointments/{created.Id}/propose",
            new ProposeAppointmentRequest(Future[2].Date, Future[2].StartTime, "Bu saatte dersim var"), TestUsers.Json);
        Assert.Equal(HttpStatusCode.OK, proposed.StatusCode);

        var pending = Assert.Single((await student.GetFromJsonAsync<List<AppointmentAcknowledgementItem>>(AcknowledgementsUrl, TestUsers.Json))!);
        Assert.Equal(AppointmentAcknowledgementKind.Rescheduled, pending.Kind);
        Assert.Equal(AppointmentStatus.Proposed, pending.Status);
        Assert.Equal((Future[0].Date, Future[0].StartTime), (pending.PreviousDate, pending.PreviousStartTime));
        Assert.Equal((Future[2].Date, Future[2].StartTime), (pending.Date, pending.StartTime));
        Assert.Equal("Bu saatte dersim var", pending.ResponseNote);

        // Öğrenci yeni saati kendisi kabul ederse ayrıca bilgilendirme gerekmez
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(student, created.Id, "accept")).StatusCode);
        Assert.Empty((await student.GetFromJsonAsync<List<AppointmentAcknowledgementItem>>(AcknowledgementsUrl, TestUsers.Json))!);
    }

    private static SlotTime PastSlot(int daysAgo) => new(Today.AddDays(-daysAgo), new TimeOnly(10, 0), new TimeOnly(10, 20));

    private static CreateAppointmentRequest Request(SlotTime slot, string? description = null) =>
        new(slot.Date, slot.StartTime, MeetingType.InPerson, MeetingTopic.AcademicStatus, description);

    private static async Task<AppointmentItem> CreateAsync(HttpClient client, SlotTime slot, string? description = null)
    {
        var response = await client.PostAsJsonAsync("/api/appointments", Request(slot, description), TestUsers.Json);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AppointmentItem>(TestUsers.Json))!;
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, int id, string action) =>
        client.PostAsJsonAsync($"/api/appointments/{id}/{action}", new AppointmentNoteRequest(null), TestUsers.Json);

    private static async Task<PagedResult<AppointmentItem>> GetListAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PagedResult<AppointmentItem>>(TestUsers.Json))!;
    }

    private static async Task<AppointmentSlots> GetSlotsAsync(HttpClient client, DateOnly? weekStart)
    {
        var url = weekStart is null ? "/api/appointment-slots" : $"/api/appointment-slots?weekStart={weekStart:yyyy-MM-dd}";
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AppointmentSlots>(TestUsers.Json))!;
    }

    /// <summary>Randevuyu doğrudan veritabanına ekler (API kurallarından bağımsız durum hazırlamak için).</summary>
    private async Task<int> AddAsync(Student student, SlotTime slot, AppointmentStatus status, Advisor? advisor = null, DateTime? createdAt = null)
    {
        await using var db = fixture.CreateContext();
        var appointment = new Appointment
        {
            StudentId = student.Id,
            AdvisorId = (advisor ?? _seed.A1).Id,
            Date = slot.Date,
            StartTime = slot.StartTime,
            EndTime = slot.EndTime,
            RequestedDate = slot.Date,
            RequestedStartTime = slot.StartTime,
            MeetingType = MeetingType.InPerson,
            Topic = MeetingTopic.AcademicStatus,
            Status = status,
            CreatedAt = createdAt ?? DateTime.UtcNow
        };
        db.Appointments.Add(appointment);
        await db.SaveChangesAsync();
        return appointment.Id;
    }

    private sealed record Seed(Student Mehmet, Student Elif, Student Zeynep, Advisor A1, Advisor A2);

    private async Task<Seed> SeedAsync()
    {
        await using var db = fixture.CreateContext();
        var bm = new Department { Code = "BM", Name = "Bilgisayar Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var a1 = TestData.Advisor("A1", bm);
        var a2 = TestData.Advisor("A2", bm);
        var mehmet = TestData.Student(StudentMehmet, bm);
        var elif = TestData.Student(StudentElif, bm);
        var zeynep = TestData.Student("220201112", bm);
        var noAdvisor = TestData.Student(StudentNoAdvisor, bm);
        db.AddRange(a1, a2, mehmet, elif, zeynep, noAdvisor);
        db.AdvisorAssignments.AddRange(TestData.Assignment(mehmet, a1), TestData.Assignment(elif, a1), TestData.Assignment(zeynep, a2));
        db.AdvisorAvailabilities.AddRange(TestData.Availability(a1, AllDay));
        await db.SaveChangesAsync();

        await TestUsers.CreateAsync(fixture.Factory, AdvisorA1, Roles.Advisor, advisorId: a1.Id);
        await TestUsers.CreateAsync(fixture.Factory, AdvisorA2, Roles.Advisor, advisorId: a2.Id);
        await TestUsers.CreateAsync(fixture.Factory, StudentMehmet, Roles.Student, studentId: mehmet.Id);
        await TestUsers.CreateAsync(fixture.Factory, StudentElif, Roles.Student, studentId: elif.Id);
        await TestUsers.CreateAsync(fixture.Factory, StudentNoAdvisor, Roles.Student, studentId: noAdvisor.Id);
        await TestUsers.CreateAsync(fixture.Factory, "bolum.admin", Roles.DepartmentAdmin, departmentId: bm.Id);
        await TestUsers.CreateAsync(fixture.Factory, "sistem.admin", Roles.SystemAdmin);

        return new Seed(mehmet, elif, zeynep, a1, a2);
    }
}
