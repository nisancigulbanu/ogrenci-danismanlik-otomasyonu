using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OgrenciDanismanlik.Application.Alerts;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.MeetingNotes;
using OgrenciDanismanlik.Application.Settings;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>
/// Uyarı kuralları, uyarıların görünürlüğü, bölüm ayarları (GANO eşiği, mezuniyet AKTS'si) ve "görüşüldü" işareti
/// (rapor F7, Senaryo 6). Ders verisi kapsam dışı olduğundan (5.9) tek uyarı türü düşük GANO'dur.
/// </summary>
[Collection(DatabaseCollection.Name)]
public class AlertsApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string AdvisorA1 = "ayse.kaya";
    private const string AdvisorA2 = "veli.demir";
    private const string StudentUser = "220201034";
    private const string BmAdmin = "bolum.admin";
    private const string SettingsUrl = "/api/settings/department";

    private static readonly DateOnly Today = TestClock.Today;
    private Seed _seed = null!;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        _seed = await SeedAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Evaluation_creates_alerts_with_default_thresholds_and_is_idempotent()
    {
        var first = await EvaluateAsync();

        Assert.Equal(new AlertEvaluationResult(Created: 3, Reopened: 0, Resolved: 0), first);
        await using var db = fixture.CreateContext();
        var alerts = await db.Alerts.Select(a => new { a.StudentId, a.Type }).ToListAsync();
        Assert.Equivalent(new[]
        {
            new { StudentId = _seed.Mehmet.Id, Type = AlertType.LowGpa },
            new { StudentId = _seed.Zeynep.Id, Type = AlertType.LowGpa },
            new { StudentId = _seed.EeStudent.Id, Type = AlertType.LowGpa },
        }, alerts);
        // Elif: GANO tam 2.00 → uyarı yok. Mezun öğrenci değerlendirilmez.

        Assert.Equal(new AlertEvaluationResult(0, 0, 0), await EvaluateAsync());
        await using var db2 = fixture.CreateContext();
        Assert.Equal(3, await db2.Alerts.CountAsync());
    }

    [Fact]
    public async Task Advisor_sees_open_alerts_with_live_values()
    {
        await EvaluateAsync();
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        var result = (await client.GetFromJsonAsync<StudentAlerts>(AlertsUrl(_seed.Mehmet), TestUsers.Json))!;

        Assert.Equal(2.00m, result.GpaThreshold);
        Assert.Null(result.FollowUp);
        var item = Assert.Single(result.Items);
        Assert.Equal((AlertType.LowGpa, 1.84m), (item.Type, item.Gpa));
    }

    [Theory]
    [InlineData(AdvisorA2)]       // başka danışmanın öğrencisi
    [InlineData(StudentUser)]     // öğrenci kendi uyarılarını da görmez
    [InlineData("sistem.admin")]
    public async Task Only_active_advisor_can_see_alerts(string userName)
    {
        await EvaluateAsync();
        var client = await TestUsers.ClientForAsync(fixture.Factory, userName);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(AlertsUrl(_seed.Mehmet))).StatusCode);
    }

    [Fact]
    public async Task Settings_default_until_department_admin_saves_them()
    {
        var admin = await TestUsers.ClientForAsync(fixture.Factory, BmAdmin);

        var settings = (await admin.GetFromJsonAsync<DepartmentSettingsDto>(SettingsUrl, TestUsers.Json))!;

        Assert.True(settings.IsDefault);
        Assert.Equal((2.00m, 240), (settings.GpaThreshold, settings.GraduationEcts));
    }

    [Fact]
    public async Task Changing_thresholds_reevaluates_only_own_department()
    {
        await EvaluateAsync();
        var admin = await TestUsers.ClientForAsync(fixture.Factory, BmAdmin);

        // Eşik 1.50: Mehmet (1.84) ve Zeynep (tam 1.50) GANO uyarıları kapanır; EE bölümündeki öğrenci etkilenmez
        var lowered = await PutSettingsAsync(admin, new DepartmentSettingsRequest(1.50m, 240));
        Assert.Equal(new AlertEvaluationResult(0, 0, 2), lowered.Evaluation);
        Assert.False(lowered.Settings.IsDefault);

        // Eşik 2.10: kapananlar yeniden açılır, Elif'e (tam 2.00) GANO uyarısı eklenir
        var raised = await PutSettingsAsync(admin, new DepartmentSettingsRequest(2.10m, 240));
        Assert.Equal(new AlertEvaluationResult(Created: 1, Reopened: 2, Resolved: 0), raised.Evaluation);

        await using var db = fixture.CreateContext();
        Assert.Null((await db.Alerts.SingleAsync(a => a.StudentId == _seed.EeStudent.Id)).ResolvedAt);
        Assert.Equal(1, await db.Alerts.CountAsync(a => a.StudentId == _seed.Elif.Id && a.ResolvedAt == null));
        // Ayar değişikliği audit log'a yazıldı
        Assert.Equal(2, await db.AuditLogs.CountAsync(l => l.EntityType == nameof(DepartmentSettings)));
    }

    [Fact]
    public async Task Invalid_settings_are_rejected_and_other_roles_cannot_change_them()
    {
        var admin = await TestUsers.ClientForAsync(fixture.Factory, BmAdmin);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PutAsJsonAsync(SettingsUrl, new DepartmentSettingsRequest(2.00m, 0), TestUsers.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PutAsJsonAsync(SettingsUrl, new DepartmentSettingsRequest(4.50m, 240), TestUsers.Json)).StatusCode);

        foreach (var user in new[] { AdvisorA1, StudentUser, "sistem.admin" })
        {
            var client = await TestUsers.ClientForAsync(fixture.Factory, user);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(SettingsUrl)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await client.PutAsJsonAsync(SettingsUrl, new DepartmentSettingsRequest(2.50m, 240), TestUsers.Json)).StatusCode);
        }
        await using var db = fixture.CreateContext();
        Assert.False(await db.DepartmentSettings.AnyAsync());
    }

    [Fact]
    public async Task Meeting_note_marks_selected_alerts_as_discussed_and_deleting_it_reopens_them()
    {
        await EvaluateAsync();
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        var alerts = (await client.GetFromJsonAsync<StudentAlerts>(AlertsUrl(_seed.Mehmet), TestUsers.Json))!;
        var gpaAlert = alerts.Items.Single(i => i.Type == AlertType.LowGpa);

        var response = await client.PostAsJsonAsync(NotesUrl(_seed.Mehmet), NoteRequest([gpaAlert.Id]), TestUsers.Json);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var note = (await response.Content.ReadFromJsonAsync<MeetingNoteItem>(TestUsers.Json))!;
        Assert.Equal([gpaAlert.Id], note.DiscussedAlertIds);

        var after = (await client.GetFromJsonAsync<StudentAlerts>(AlertsUrl(_seed.Mehmet), TestUsers.Json))!;
        var discussed = after.Items.Single(i => i.Id == gpaAlert.Id);
        Assert.NotNull(discussed.DiscussedAt);
        Assert.Equal(Today, discussed.DiscussedMeetingDate);
        Assert.Single(after.Items);                               // görüşülen uyarı koşul sürdükçe görünmeye devam eder

        // Görüşülmüş uyarı başka bir notta tekrar seçilemez
        var again = await client.PostAsJsonAsync(NotesUrl(_seed.Mehmet), NoteRequest([gpaAlert.Id]), TestUsers.Json);
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/meeting-notes/{note.Id}")).StatusCode);
        await using var db = fixture.CreateContext();
        var reopened = await db.Alerts.SingleAsync(a => a.Id == gpaAlert.Id);
        Assert.Null(reopened.DiscussedAt);
        Assert.Null(reopened.DiscussedInMeetingNoteId);
    }

    [Fact]
    public async Task Editing_note_can_change_discussed_alerts()
    {
        await EvaluateAsync();
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        var alertId = (await client.GetFromJsonAsync<StudentAlerts>(AlertsUrl(_seed.Mehmet), TestUsers.Json))!.Items.Single().Id;
        var created = await client.PostAsJsonAsync(NotesUrl(_seed.Mehmet), NoteRequest([alertId]), TestUsers.Json);
        var note = (await created.Content.ReadFromJsonAsync<MeetingNoteItem>(TestUsers.Json))!;

        // Seçimden çıkarılan uyarı yeniden açık olur
        var cleared = await client.PutAsJsonAsync($"/api/meeting-notes/{note.Id}", NoteRequest([]), TestUsers.Json);
        Assert.Equal(HttpStatusCode.OK, cleared.StatusCode);
        Assert.Empty((await cleared.Content.ReadFromJsonAsync<MeetingNoteItem>(TestUsers.Json))!.DiscussedAlertIds);
        await using (var db = fixture.CreateContext())
        {
            Assert.Null((await db.Alerts.SingleAsync(a => a.Id == alertId)).DiscussedAt);
        }

        // Yeniden seçilince tekrar "görüşüldü" olur
        var reselected = await client.PutAsJsonAsync($"/api/meeting-notes/{note.Id}", NoteRequest([alertId]), TestUsers.Json);
        Assert.Equal([alertId], (await reselected.Content.ReadFromJsonAsync<MeetingNoteItem>(TestUsers.Json))!.DiscussedAlertIds);
        await using var check = fixture.CreateContext();
        Assert.NotNull((await check.Alerts.SingleAsync(a => a.Id == alertId)).DiscussedAt);
    }

    [Fact]
    public async Task Alerts_of_another_student_cannot_be_linked_to_a_note()
    {
        await EvaluateAsync();
        await using (var db = fixture.CreateContext())
        {
            var zeynepAlert = await db.Alerts.SingleAsync(a => a.StudentId == _seed.Zeynep.Id);
            var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

            var response = await client.PostAsJsonAsync(NotesUrl(_seed.Mehmet), NoteRequest([zeynepAlert.Id]), TestUsers.Json);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
        await using var check = fixture.CreateContext();
        Assert.False(await check.MeetingNotes.AnyAsync());
        Assert.False(await check.Alerts.AnyAsync(a => a.DiscussedAt != null));
    }

    [Fact]
    public async Task Student_list_shows_attention_status_and_filters_by_it()
    {
        await EvaluateAsync();
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        var all = (await client.GetFromJsonAsync<PagedResult<StudentListItem>>("/api/students", TestUsers.Json))!;
        var mehmet = all.Items.Single(i => i.Id == _seed.Mehmet.Id);
        var elif = all.Items.Single(i => i.Id == _seed.Elif.Id);
        Assert.Equal((true, true), (mehmet.RequiresAttention, mehmet.GpaAtRisk));
        Assert.Equal((false, false), (elif.RequiresAttention, elif.GpaAtRisk));     // tam 2.00 risk değil

        Assert.Equal([_seed.Mehmet.Id], await ListIdsAsync(client, "?status=attention"));
        Assert.Equal([_seed.Elif.Id], await ListIdsAsync(client, "?status=normal"));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/students?status=yok")).StatusCode);

        // Elle takip: en son notta takip işareti olan öğrenci "Dikkat" sayılır
        var followUp = await client.PostAsJsonAsync(NotesUrl(_seed.Elif),
            NoteRequest([]) with { RequiresFollowUp = true, NextMeetingDate = Today.AddDays(7), FollowUpReason = "Ailevi sorun" }, TestUsers.Json);
        Assert.Equal(HttpStatusCode.Created, followUp.StatusCode);
        Assert.Equal(new[] { _seed.Elif.Id, _seed.Mehmet.Id }.Order(), (await ListIdsAsync(client, "?status=attention")).Order());
        var elifAlerts = (await client.GetFromJsonAsync<StudentAlerts>(AlertsUrl(_seed.Elif), TestUsers.Json))!;
        Assert.Empty(elifAlerts.Items);
        Assert.Equal(Today.AddDays(7), elifAlerts.FollowUp!.NextMeetingDate);
        Assert.Equal("Ailevi sorun", elifAlerts.FollowUp.FollowUpReason);
    }

    [Fact]
    public async Task Department_admin_sees_alerts_and_attention_data_of_own_department_like_advisors()
    {
        await EvaluateAsync();
        var admin = await TestUsers.ClientForAsync(fixture.Factory, BmAdmin);
        var advisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        var list = (await admin.GetFromJsonAsync<PagedResult<StudentListItem>>("/api/students", TestUsers.Json))!;
        Assert.All(list.Items, i => Assert.NotNull(i.RequiresAttention));
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/students?status=attention")).StatusCode);

        // Uyarılar danışmanın gördüğüyle aynı; başka bölümün öğrencisi açılmaz
        var adminAlerts = (await admin.GetFromJsonAsync<StudentAlerts>(AlertsUrl(_seed.Mehmet), TestUsers.Json))!;
        var advisorAlerts = (await advisor.GetFromJsonAsync<StudentAlerts>(AlertsUrl(_seed.Mehmet), TestUsers.Json))!;
        Assert.NotEmpty(adminAlerts.Items);
        Assert.Equal(advisorAlerts.Items.Select(i => i.Id), adminAlerts.Items.Select(i => i.Id));
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(AlertsUrl(_seed.EeStudent))).StatusCode);
    }

    [Fact]
    public async Task Student_detail_and_list_use_department_settings()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        var before = (await client.GetFromJsonAsync<StudentDetail>($"/api/students/{_seed.Mehmet.Id}", TestUsers.Json))!;
        Assert.Equal((2.00m, 240), (before.GpaRiskThreshold, before.GraduationEcts));   // kayıt yokken varsayılanlar

        await using (var db = fixture.CreateContext())
        {
            db.DepartmentSettings.Add(new DepartmentSettings
            {
                DepartmentId = _seed.Bm.Id, GpaThreshold = 2.50m, GraduationEcts = 180, UpdatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        var detail = (await client.GetFromJsonAsync<StudentDetail>($"/api/students/{_seed.Mehmet.Id}", TestUsers.Json))!;
        Assert.Equal((2.50m, 180), (detail.GpaRiskThreshold, detail.GraduationEcts));
        var list = (await client.GetFromJsonAsync<PagedResult<StudentListItem>>("/api/students", TestUsers.Json))!;
        Assert.All(list.Items, i => Assert.Equal(180, i.GraduationEcts));
        Assert.True(list.Items.Single(i => i.Id == _seed.Elif.Id).GpaAtRisk);           // 2.00 < 2.50
    }

    private async Task<AlertEvaluationResult> EvaluateAsync()
    {
        using var scope = fixture.Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IAlertEvaluator>().EvaluateAsync();
    }

    private static async Task<DepartmentSettingsUpdateResult> PutSettingsAsync(HttpClient client, DepartmentSettingsRequest request)
    {
        var response = await client.PutAsJsonAsync(SettingsUrl, request, TestUsers.Json);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<DepartmentSettingsUpdateResult>(TestUsers.Json))!;
    }

    private static async Task<List<int>> ListIdsAsync(HttpClient client, string query) =>
        (await client.GetFromJsonAsync<PagedResult<StudentListItem>>("/api/students" + query, TestUsers.Json))!.Items.Select(i => i.Id).ToList();

    private static MeetingNoteRequest NoteRequest(IReadOnlyList<int> alertIds) =>
        new(Today, MeetingType.InPerson, MeetingTopic.AcademicStatus, "Akademik durum konuşuldu.", null, null, false, false, null, alertIds);

    private static string AlertsUrl(Student student) => $"/api/students/{student.Id}/alerts";

    private static string NotesUrl(Student student) => $"/api/students/{student.Id}/meeting-notes";

    private sealed record Seed(Department Bm, Student Mehmet, Student Elif, Student Zeynep, Student EeStudent);

    /// <summary>
    /// Güncel dönem (bugünden 60 gün önce başlamış). BM: A1'in öğrencileri Mehmet (GANO 1.84) ve Elif (GANO tam 2.00),
    /// A2'nin öğrencisi Zeynep (GANO 1.50), mezun bir öğrenci (GANO 1.20). EE: GANO 1.90 olan bir öğrenci.
    /// </summary>
    private async Task<Seed> SeedAsync()
    {
        await using var db = fixture.CreateContext();
        var bm = new Department { Code = "BM", Name = "Bilgisayar Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var ee = new Department { Code = "EE", Name = "Elektrik-Elektronik Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var previous = new Term { AcademicYear = "2025-2026", Season = TermSeason.Spring, StartDate = Today.AddDays(-250), EndDate = Today.AddDays(-120) };
        var current = new Term { AcademicYear = "2026-2027", Season = TermSeason.Fall, StartDate = Today.AddDays(-60), EndDate = Today.AddDays(60) };
        var a1 = TestData.Advisor("A1", bm);
        var a2 = TestData.Advisor("A2", bm);

        var mehmet = Student("220201034", bm, 1.84m);
        var elif = Student("230201012", bm, 2.00m);
        var zeynep = Student("220201112", bm, 1.50m);
        var graduate = Student("190201001", bm, 1.20m);
        graduate.Status = StudentStatus.Graduated;
        var eeStudent = Student("230301005", ee, 1.90m);

        db.AddRange(previous, current, a1, a2, mehmet, elif, zeynep, graduate, eeStudent);
        db.AdvisorAssignments.AddRange(TestData.Assignment(mehmet, a1), TestData.Assignment(elif, a1), TestData.Assignment(zeynep, a2));
        await db.SaveChangesAsync();

        await TestUsers.CreateAsync(fixture.Factory, AdvisorA1, Roles.Advisor, advisorId: a1.Id);
        await TestUsers.CreateAsync(fixture.Factory, AdvisorA2, Roles.Advisor, advisorId: a2.Id);
        await TestUsers.CreateAsync(fixture.Factory, StudentUser, Roles.Student, studentId: mehmet.Id);
        await TestUsers.CreateAsync(fixture.Factory, BmAdmin, Roles.DepartmentAdmin, departmentId: bm.Id);
        await TestUsers.CreateAsync(fixture.Factory, "sistem.admin", Roles.SystemAdmin);

        return new Seed(bm, mehmet, elif, zeynep, eeStudent);
    }

    private static Student Student(string number, Department department, decimal gpa)
    {
        var student = TestData.Student(number, department);
        student.Gpa = gpa;
        return student;
    }
}
