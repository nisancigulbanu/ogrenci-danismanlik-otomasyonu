using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OgrenciDanismanlik.Application.AdvisorAssignments;
using OgrenciDanismanlik.Application.Alerts;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.Documents;
using OgrenciDanismanlik.Application.MeetingNotes;
using OgrenciDanismanlik.Application.Notifications;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>Sistem içi bildirimler: üretim noktaları, gün içi özetler, erişim ve gizlilik (rapor F12).</summary>
[Collection(DatabaseCollection.Name)]
public class NotificationsApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string AdvisorA1 = "ayse.kaya";
    private const string AdvisorA2 = "veli.demir";
    private const string StudentMehmet = "220201034";
    private const string StudentElif = "230201012";
    private const string StudentNoAdvisor = "240201099";
    private const string Admin = "bolum.admin";
    private const string Secret = "SAKLI7731";

    private static readonly DateOnly Today = TestClock.Today;
    private static readonly byte[] Pdf = "%PDF-1.4\n%%EOF"u8.ToArray();

    private static readonly AvailabilityWindow[] AllDay = Enumerable.Range(1, 5)
        .Select(d => new AvailabilityWindow((DayOfWeek)d, new TimeOnly(8, 0), new TimeOnly(20, 0))).ToArray();

    private static readonly IReadOnlyList<SlotTime> Future = FutureSlots();

    private Seed _seed = null!;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        _seed = await SeedAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // --- Randevu ---

    [Fact]
    public async Task Appointment_flow_notifies_the_other_side()
    {
        var student = await Client(StudentMehmet);
        var advisor = await Client(AdvisorA1);

        var created = await CreateAppointmentAsync(student, Future[0]);
        var advisorList = await ListAsync(advisor);
        var requested = Assert.Single(advisorList.Items);
        Assert.Equal(NotificationType.AppointmentRequested, requested.Type);
        Assert.Equal("Yeni randevu talebi", requested.Title);
        Assert.Equal($"Test {StudentMehmet} · {NotificationTexts.When(Future[0].Date, Future[0].StartTime)} · Akademik durum", requested.Body);
        Assert.Equal("/randevular", requested.Link);
        Assert.False(requested.IsRead);

        await advisor.PostAsJsonAsync($"/api/appointments/{created}/propose",
            new ProposeAppointmentRequest(Future[3].Date, Future[3].StartTime, null), TestUsers.Json);
        var proposed = Assert.Single((await ListAsync(student)).Items);
        Assert.Equal(NotificationType.AppointmentProposed, proposed.Type);
        Assert.Contains(NotificationTexts.When(Future[3].Date, Future[3].StartTime), proposed.Body);
        Assert.Equal("/randevularim", proposed.Link);

        await student.PostAsJsonAsync($"/api/appointments/{created}/accept", new { }, TestUsers.Json);
        await student.PostAsJsonAsync($"/api/appointments/{created}/cancel", new AppointmentNoteRequest(null), TestUsers.Json);

        Assert.Equal(
            [NotificationType.AppointmentCancelled, NotificationType.AppointmentProposalAccepted, NotificationType.AppointmentRequested],
            (await ListAsync(advisor)).Items.Select(n => n.Type));
    }

    [Fact]
    public async Task Approval_rejection_and_advisor_cancel_notify_the_student()
    {
        var approve = await AddAppointmentAsync(_seed.Mehmet, Future[0], AppointmentStatus.Pending);
        var reject = await AddAppointmentAsync(_seed.Mehmet, Future[1], AppointmentStatus.Pending);
        var advisor = await Client(AdvisorA1);

        await advisor.PostAsJsonAsync($"/api/appointments/{approve}/approve", new { }, TestUsers.Json);
        await advisor.PostAsJsonAsync($"/api/appointments/{reject}/reject", new AppointmentNoteRequest(null), TestUsers.Json);
        await advisor.PostAsJsonAsync($"/api/appointments/{approve}/cancel", new AppointmentNoteRequest("Toplantı çıktı."), TestUsers.Json);

        var types = (await ListAsync(await Client(StudentMehmet))).Items.Select(n => n.Type).ToList();
        Assert.Equal([NotificationType.AppointmentCancelled, NotificationType.AppointmentRejected, NotificationType.AppointmentApproved], types);
    }

    [Fact]
    public async Task Marking_outcome_does_not_notify()
    {
        var past = await AddAppointmentAsync(_seed.Mehmet, new SlotTime(Today.AddDays(-1), new TimeOnly(10, 0), new TimeOnly(10, 20)),
            AppointmentStatus.Approved);
        var advisor = await Client(AdvisorA1);

        Assert.Equal(HttpStatusCode.OK, (await advisor.PostAsJsonAsync($"/api/appointments/{past}/complete", new { }, TestUsers.Json)).StatusCode);

        await using var db = fixture.CreateContext();
        Assert.False(await db.Notifications.AnyAsync());
    }

    [Fact]
    public async Task Failed_request_creates_no_notification()
    {
        await AddAppointmentAsync(_seed.Elif, Future[0], AppointmentStatus.Approved);
        var student = await Client(StudentMehmet);

        var response = await student.PostAsJsonAsync("/api/appointments",
            new CreateAppointmentRequest(Future[0].Date, Future[0].StartTime, MeetingType.InPerson, MeetingTopic.AcademicStatus, null), TestUsers.Json);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await using var db = fixture.CreateContext();
        Assert.False(await db.Notifications.AnyAsync());
    }

    // --- Serbest metin kopyalanmaz (kullanıcı eklemesi) ---

    [Fact]
    public async Task Free_text_is_never_copied_into_notifications()
    {
        var student = await Client(StudentMehmet);
        var advisor = await Client(AdvisorA1);

        var rejected = await CreateAppointmentAsync(student, Future[0], description: $"{Secret}-ACIKLAMA");
        await advisor.PostAsJsonAsync($"/api/appointments/{rejected}/reject", new AppointmentNoteRequest($"{Secret}-RET"), TestUsers.Json);
        var proposed = await CreateAppointmentAsync(student, Future[1]);
        await advisor.PostAsJsonAsync($"/api/appointments/{proposed}/propose",
            new ProposeAppointmentRequest(Future[2].Date, Future[2].StartTime, $"{Secret}-ONERI"), TestUsers.Json);

        var document = await UploadAsync(student, $"{Secret}-dosya.pdf", $"{Secret}-BELGE");
        await advisor.PostAsJsonAsync($"/api/documents/{document}/review",
            new ReviewDocumentRequest(DocumentStatus.CorrectionRequested, $"{Secret}-DUZELTME"), TestUsers.Json);

        await using var db = fixture.CreateContext();
        Assert.True(await db.Notifications.CountAsync() >= 5);
        Assert.False(await db.Notifications.AnyAsync(n => n.Title.Contains(Secret) || n.Body.Contains(Secret)));
        var correction = await db.Notifications.SingleAsync(n => n.Type == NotificationType.DocumentCorrectionRequested);
        Assert.Equal("Dilekçe", correction.Body);
    }

    // --- Belge ---

    [Fact]
    public async Task Document_upload_notifies_active_advisor_and_review_notifies_student()
    {
        var student = await Client(StudentMehmet);
        var document = await UploadAsync(student, "a.pdf");
        await UploadAsync(await Client(StudentNoAdvisor), "b.pdf");   // danışmanı yok: bildirim yok

        var uploaded = Assert.Single((await ListAsync(await Client(AdvisorA1))).Items);
        Assert.Equal(NotificationType.DocumentUploaded, uploaded.Type);
        Assert.Equal($"Test {StudentMehmet} · Dilekçe", uploaded.Body);

        await (await Client(AdvisorA1)).PostAsJsonAsync($"/api/documents/{document}/review",
            new ReviewDocumentRequest(DocumentStatus.Reviewed, null), TestUsers.Json);
        Assert.Equal(NotificationType.DocumentReviewed, Assert.Single((await ListAsync(student)).Items).Type);

        await using var db = fixture.CreateContext();
        Assert.Equal(2, await db.Notifications.CountAsync());
    }

    [Fact]
    public async Task Document_notification_goes_to_current_advisor_after_reassignment()
    {
        await AssignAsync(await Client(Admin), [_seed.Elif.Id], _seed.A2.Id);
        await (await Client(AdvisorA2)).PostAsync("/api/notifications/read-all", null);

        await UploadAsync(await Client(StudentElif), "e.pdf");

        Assert.Equal(NotificationType.DocumentUploaded, Assert.Single((await ListAsync(await Client(AdvisorA2), "?unreadOnly=true")).Items).Type);
        await using var db = fixture.CreateContext();
        Assert.False(await db.Notifications.AnyAsync(n => n.RecipientAdvisorId == _seed.A1.Id));
    }

    // --- Danışman değişimi ---

    [Fact]
    public async Task Reassignment_notifies_student_and_summarises_for_new_advisor()
    {
        await AddAppointmentAsync(_seed.Elif, Future[0], AppointmentStatus.Approved);   // A1 ile; iptal edilecek
        var admin = await Client(Admin);

        await AssignAsync(admin, [_seed.Elif.Id], _seed.A2.Id);
        var studentNote = Assert.Single((await ListAsync(await Client(StudentElif))).Items);
        Assert.Equal(NotificationType.AdvisorChanged, studentNote.Type);
        Assert.Equal("Yeni danışmanınız: Dr. Öğr. Üyesi Test A2 · Önceki danışmanınızla olan 1 randevunuz iptal edildi", studentNote.Body);

        var a2 = await Client(AdvisorA2);
        var summary = Assert.Single((await ListAsync(a2)).Items);
        Assert.Equal("1 öğrenci danışmanlığınıza atandı", summary.Body);

        // Aynı gün ikinci atama: okunmamış özet güncellenir, yeni bildirim açılmaz
        await AssignAsync(admin, [_seed.Mehmet.Id], _seed.A2.Id);
        var updated = Assert.Single((await ListAsync(a2)).Items);
        Assert.Equal(summary.Id, updated.Id);
        Assert.Equal("2 öğrenci danışmanlığınıza atandı", updated.Body);

        // Okunduktan sonraki atama yeni özet açar
        Assert.Equal(HttpStatusCode.NoContent, (await a2.PostAsync($"/api/notifications/{summary.Id}/read", null)).StatusCode);
        await AssignAsync(admin, [_seed.NoAdvisor.Id], _seed.A2.Id);
        var items = (await ListAsync(a2)).Items;
        Assert.Equal(2, items.Count);
        Assert.Equal("1 öğrenci danışmanlığınıza atandı", items[0].Body);
        Assert.False(items[0].IsRead);
        Assert.True(items[1].IsRead);
    }

    [Fact]
    public async Task Former_advisor_no_longer_sees_notifications_about_the_student()
    {
        await CreateAppointmentAsync(await Client(StudentElif), Future[0]);
        var a1 = await Client(AdvisorA1);
        Assert.Single((await ListAsync(a1)).Items);

        await AssignAsync(await Client(Admin), [_seed.Elif.Id], _seed.A2.Id);

        var after = await ListAsync(a1);
        Assert.Empty(after.Items);
        Assert.Equal(0, after.UnreadCount);
        Assert.Equal(0, (await SummaryAsync(a1)).UnreadCount);
    }

    // --- Uyarılar ---

    [Fact]
    public async Task Threshold_change_creates_daily_alert_summary_per_advisor()
    {
        var admin = await Client(Admin);

        await PutThresholdsAsync(admin, gpa: 2.60m, absence: 0, repeat: 10);    // GANO: Mehmet, Elif (A1), Zeynep (A2)
        var a1 = await Client(AdvisorA1);
        var first = Assert.Single((await ListAsync(a1)).Items);
        Assert.Equal(NotificationType.AlertsSummary, first.Type);
        Assert.Equal("2 öğrencide yeni uyarı: GANO", first.Body);
        Assert.Equal("/ogrencilerim?durum=dikkat", first.Link);
        Assert.Equal("1 öğrencide yeni uyarı: GANO", Assert.Single((await ListAsync(await Client(AdvisorA2))).Items).Body);

        // Aynı gün yeni uyarılar: okunmamış özet güncellenir (aynı öğrenciler sayıyı artırmaz, tür eklenir)
        await PutThresholdsAsync(admin, gpa: 2.60m, absence: 0, repeat: 2);    // ders tekrarı: Mehmet (3.), Elif (2.)
        var updated = Assert.Single((await ListAsync(a1)).Items);
        Assert.Equal(first.Id, updated.Id);
        Assert.Equal("2 öğrencide yeni uyarı: GANO, ders tekrarı", updated.Body);

        // Okunduktan sonra yeni uyarı yeni özet açar
        await a1.PostAsync("/api/notifications/read-all", null);
        await PutThresholdsAsync(admin, gpa: 2.60m, absence: 1, repeat: 2);    // devamsızlık: Mehmet (3/4)
        var items = (await ListAsync(a1)).Items;
        Assert.Equal(2, items.Count);
        Assert.Equal("1 öğrencide yeni uyarı: devamsızlık", items[0].Body);
    }

    [Fact]
    public async Task Alert_reopened_by_deleting_a_meeting_note_does_not_notify()
    {
        var admin = await Client(Admin);
        await PutThresholdsAsync(admin, gpa: 2.00m, absence: 0, repeat: 10);    // GANO: Mehmet
        var a1 = await Client(AdvisorA1);
        await a1.PostAsync("/api/notifications/read-all", null);

        int alertId;
        await using (var db = fixture.CreateContext())
        {
            alertId = (await db.Alerts.SingleAsync(a => a.StudentId == _seed.Mehmet.Id)).Id;
        }
        var note = await a1.PostAsJsonAsync($"/api/students/{_seed.Mehmet.Id}/meeting-notes",
            new MeetingNoteRequest(Today, MeetingType.InPerson, MeetingTopic.AcademicStatus, "Görüşüldü.", null, null, false, false, null, [alertId]),
            TestUsers.Json);
        var noteId = (await note.Content.ReadFromJsonAsync<MeetingNoteItem>(TestUsers.Json))!.Id;
        Assert.Equal(HttpStatusCode.NoContent, (await a1.DeleteAsync($"/api/meeting-notes/{noteId}")).StatusCode);

        await using var check = fixture.CreateContext();
        Assert.Null((await check.Alerts.SingleAsync(a => a.Id == alertId)).DiscussedAt);   // uyarı yeniden açık
        Assert.Equal(0, (await SummaryAsync(a1)).UnreadCount);
    }

    [Fact]
    public async Task Evaluation_without_notify_creates_no_notification()
    {
        await using (var db = fixture.CreateContext())
        {
            db.DepartmentAlertSettings.Add(new DepartmentAlertSettings
            {
                DepartmentId = _seed.Department.Id, GpaThreshold = 2.60m, AbsenceMarginWeeks = 1, RepeatAttemptThreshold = 2, MissingCourseThreshold = 1
            });
            await db.SaveChangesAsync();
        }
        using var scope = fixture.Factory.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<IAlertEvaluator>().EvaluateAsync(notify: false);

        Assert.True(result.Created > 0);
        await using var check = fixture.CreateContext();
        Assert.False(await check.Notifications.AnyAsync());
    }

    // --- Erişim ve özet ---

    [Fact]
    public async Task Users_see_and_mark_only_their_own_notifications()
    {
        await CreateAppointmentAsync(await Client(StudentMehmet), Future[0]);
        await UploadAsync(await Client(StudentElif), "e.pdf");
        // Elif'e (başka bir öğrenciye) gelen bildirim Mehmet'in listesinde görünmemeli
        var elifAppointment = await AddAppointmentAsync(_seed.Elif, Future[1], AppointmentStatus.Pending);
        await (await Client(AdvisorA1)).PostAsJsonAsync($"/api/appointments/{elifAppointment}/approve", new { }, TestUsers.Json);
        Assert.Single((await ListAsync(await Client(StudentElif))).Items);
        await using (var db = fixture.CreateContext())
        {
            Assert.Equal(2, await db.Notifications.CountAsync(n => n.RecipientAdvisorId == _seed.A1.Id));
        }
        var advisorNotification = (await ListAsync(await Client(AdvisorA1))).Items[0];

        var student = await Client(StudentMehmet);
        Assert.Empty((await ListAsync(student)).Items);
        Assert.Equal(HttpStatusCode.NotFound, (await student.PostAsync($"/api/notifications/{advisorNotification.Id}/read", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await student.PostAsync("/api/notifications/read-all", null)).StatusCode);
        Assert.Equal(2, (await SummaryAsync(await Client(AdvisorA1))).UnreadCount);   // öğrencinin read-all'ı dokunmadı

        foreach (var user in new[] { Admin, "sistem.admin" })
        {
            var client = await Client(user);
            Assert.Empty((await ListAsync(client)).Items);
            Assert.Equal(new NotificationSummary(0, 0, 0), await SummaryAsync(client));
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await fixture.Factory.CreateClient().GetAsync("/api/notifications/summary")).StatusCode);
    }

    [Fact]
    public async Task Summary_counts_unread_and_pending_work_for_menu_badges()
    {
        await AddAppointmentAsync(_seed.Mehmet, Future[0], AppointmentStatus.Pending);
        await AddAppointmentAsync(_seed.Elif, Future[1], AppointmentStatus.Pending);
        await AddAppointmentAsync(_seed.Mehmet, new SlotTime(Today.AddDays(-1), new TimeOnly(10, 0), new TimeOnly(10, 20)),
            AppointmentStatus.Pending);   // süresi doldu
        await AddAppointmentAsync(_seed.Zeynep, Future[2], AppointmentStatus.Pending, _seed.A2);   // başka danışman
        await UploadAsync(await Client(StudentMehmet), "a.pdf");

        var a1 = await Client(AdvisorA1);
        Assert.Equal(new NotificationSummary(1, 2, 1), await SummaryAsync(a1));

        var list = await ListAsync(a1, "?unreadOnly=true");
        Assert.Equal(1, list.UnreadCount);
        await a1.PostAsync($"/api/notifications/{list.Items[0].Id}/read", null);
        Assert.Equal(0, (await SummaryAsync(a1)).UnreadCount);
        Assert.Empty((await ListAsync(a1, "?unreadOnly=true")).Items);
        Assert.Single((await ListAsync(a1)).Items);
    }

    // --- Yardımcılar ---

    private Task<HttpClient> Client(string userName) => TestUsers.ClientForAsync(fixture.Factory, userName);

    private static IReadOnlyList<SlotTime> FutureSlots()
    {
        var now = TestClock.LocalNow;
        var week = AppointmentRules.WeekStart(DateOnly.FromDateTime(now));
        return Enumerable.Range(0, 3)
            .SelectMany(i => AppointmentRules.GenerateSlots(AllDay, week.AddDays(7 * i), 20))
            .Where(s => s.Start > now.AddHours(1) && s.Date <= DateOnly.FromDateTime(now).AddDays(20))
            .ToList();
    }

    private static async Task<NotificationList> ListAsync(HttpClient client, string query = "")
    {
        var response = await client.GetAsync("/api/notifications" + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<NotificationList>(TestUsers.Json))!;
    }

    private static async Task<NotificationSummary> SummaryAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<NotificationSummary>("/api/notifications/summary", TestUsers.Json))!;

    private static async Task<int> CreateAppointmentAsync(HttpClient student, SlotTime slot, string? description = null)
    {
        var response = await student.PostAsJsonAsync("/api/appointments",
            new CreateAppointmentRequest(slot.Date, slot.StartTime, MeetingType.InPerson, MeetingTopic.AcademicStatus, description), TestUsers.Json);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AppointmentItem>(TestUsers.Json))!.Id;
    }

    private static async Task<int> UploadAsync(HttpClient student, string fileName, string? description = null)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(Pdf);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(file, "file", fileName);
        form.Add(new StringContent(nameof(DocumentType.Petition)), "type");
        if (description is not null)
        {
            form.Add(new StringContent(description), "description");
        }
        var response = await student.PostAsync("/api/documents", form);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<DocumentItem>(TestUsers.Json))!.Id;
    }

    private static async Task AssignAsync(HttpClient admin, IReadOnlyList<int> studentIds, int advisorId) =>
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync("/api/advisor-assignments",
            new AssignAdvisorRequest(studentIds, advisorId, null), TestUsers.Json)).StatusCode);

    private static async Task PutThresholdsAsync(HttpClient admin, decimal gpa, int absence, int repeat) =>
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync("/api/settings/alerts",
            new AlertSettingsRequest(gpa, absence, repeat, 1), TestUsers.Json)).StatusCode);

    private async Task<int> AddAppointmentAsync(Student student, SlotTime slot, AppointmentStatus status, Advisor? advisor = null)
    {
        await using var db = fixture.CreateContext();
        var appointment = new Appointment
        {
            StudentId = student.Id, AdvisorId = (advisor ?? _seed.A1).Id, Date = slot.Date, StartTime = slot.StartTime, EndTime = slot.EndTime,
            RequestedDate = slot.Date, RequestedStartTime = slot.StartTime, MeetingType = MeetingType.InPerson,
            Topic = MeetingTopic.AcademicStatus, Status = status, CreatedAt = DateTime.UtcNow
        };
        db.Appointments.Add(appointment);
        await db.SaveChangesAsync();
        return appointment.Id;
    }

    private sealed record Seed(Department Department, Student Mehmet, Student Elif, Student Zeynep, Student NoAdvisor, Advisor A1, Advisor A2);

    private async Task<Seed> SeedAsync()
    {
        await using var db = fixture.CreateContext();
        var bm = new Department { Code = "BM", Name = "Bilgisayar Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var term = new Term { AcademicYear = "2026-2027", Season = TermSeason.Fall, StartDate = Today.AddDays(-60), EndDate = Today.AddDays(60) };
        var networks = new Course { Code = "BM309", Name = "Bilgisayar Ağları", Credit = 3, Ects = 5 };
        var databases = new Course { Code = "BM305", Name = "Veritabanı", Credit = 4, Ects = 6 };
        var a1 = TestData.Advisor("A1", bm);
        var a2 = TestData.Advisor("A2", bm);
        var mehmet = TestData.Student(StudentMehmet, bm);
        mehmet.Gpa = 1.84m;
        var elif = TestData.Student(StudentElif, bm);
        var zeynep = TestData.Student("220201112", bm);
        zeynep.Gpa = 1.50m;
        var noAdvisor = TestData.Student(StudentNoAdvisor, bm);
        noAdvisor.Gpa = 3.50m;
        db.AddRange(bm, term, networks, databases, a1, a2, mehmet, elif, zeynep, noAdvisor);
        db.AdvisorAssignments.AddRange(TestData.Assignment(mehmet, a1), TestData.Assignment(elif, a1), TestData.Assignment(zeynep, a2));
        db.StudentCourseEnrollments.AddRange(
            Enrollment(mehmet, networks, term, attempt: 1, absence: 3),
            Enrollment(mehmet, databases, term, attempt: 3, absence: 0),
            Enrollment(elif, networks, term, attempt: 2, absence: 0));
        db.AdvisorAvailabilities.AddRange(AllDay.Select(w => new AdvisorAvailability
        {
            Advisor = a1, DayOfWeek = w.DayOfWeek, StartTime = w.StartTime, EndTime = w.EndTime
        }));
        await db.SaveChangesAsync();

        await TestUsers.CreateAsync(fixture.Factory, AdvisorA1, Roles.Advisor, advisorId: a1.Id);
        await TestUsers.CreateAsync(fixture.Factory, AdvisorA2, Roles.Advisor, advisorId: a2.Id);
        await TestUsers.CreateAsync(fixture.Factory, StudentMehmet, Roles.Student, studentId: mehmet.Id);
        await TestUsers.CreateAsync(fixture.Factory, StudentElif, Roles.Student, studentId: elif.Id);
        await TestUsers.CreateAsync(fixture.Factory, StudentNoAdvisor, Roles.Student, studentId: noAdvisor.Id);
        await TestUsers.CreateAsync(fixture.Factory, Admin, Roles.DepartmentAdmin, departmentId: bm.Id);
        await TestUsers.CreateAsync(fixture.Factory, "sistem.admin", Roles.SystemAdmin);
        return new Seed(bm, mehmet, elif, zeynep, noAdvisor, a1, a2);
    }

    private static StudentCourseEnrollment Enrollment(Student student, Course course, Term term, int attempt, int absence) => new()
    {
        Student = student, Course = course, Term = term, Status = EnrollmentStatus.Enrolled, AttemptNumber = attempt,
        AbsenceCount = absence, AbsenceLimit = 4
    };
}
