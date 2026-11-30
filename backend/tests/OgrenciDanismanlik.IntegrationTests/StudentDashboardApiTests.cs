using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Dashboard;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>
/// Öğrenci ana sayfası (rapor Bölüm 4 ve 12): yalnızca kendi verisi; uyarı, eşik, takip ve paylaşılmamış notlar dönmez
/// (K-20, K-34); randevu ve belge sayıları.
/// </summary>
[Collection(DatabaseCollection.Name)]
public class StudentDashboardApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string MehmetUser = "220201034";
    private const string NoAdvisorUser = "230201099";
    private const string AdvisorA1 = "ayse.kaya";
    private const string Url = "/api/student/dashboard";

    private static readonly DateOnly Today = TestClock.Today;
    private Seed _seed = null!;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        _seed = await SeedAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [InlineData(AdvisorA1)]
    [InlineData("bolum.admin")]
    [InlineData("sistem.admin")]
    public async Task Only_students_can_see_the_dashboard(string userName)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, userName);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Url)).StatusCode);
    }

    [Fact]
    public async Task Anonymous_request_is_rejected()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await fixture.Factory.CreateClient().GetAsync(Url)).StatusCode);
    }

    [Fact]
    public async Task Shows_own_advisor_and_academic_summary_without_thresholds_or_alerts()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, MehmetUser);

        var response = await client.GetAsync(Url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync();
        // Danışmanın iç bilgileri ve risk eşikleri alan olarak hiç yok (K-20, K-34)
        foreach (var hidden in new[] { "gpaRiskThreshold", "alerts", "requiresAttention", "gpaAtRisk", "requiresFollowUp", "nextMeetingDate", "discussedAlertIds" })
        {
            Assert.DoesNotContain($"\"{hidden}\"", json, StringComparison.OrdinalIgnoreCase);
        }

        var dashboard = JsonSerializer.Deserialize<StudentDashboard>(json, TestUsers.Json)!;
        Assert.Equal(Today, dashboard.Today);
        Assert.Equal("Mehmet", dashboard.FirstName);
        Assert.Equal(("Test", "A1", "Mühendislik Fakültesi"), (dashboard.Advisor!.FirstName, dashboard.Advisor.LastName, dashboard.Advisor.FacultyName));

        var academic = dashboard.Academic;
        Assert.Equal(1.50m, academic.Gpa);
        Assert.Equal(1.70m, academic.LastTermGpa);                        // en son dönem
        Assert.Equal((240, 90), (academic.GraduationEcts, academic.TotalEcts));
        Assert.Equal(11, academic.CurrentTermEcts);
        Assert.Equal(["BM301", "BM305", "BM309"], academic.CurrentCourses.Select(c => c.Code));
        Assert.Equal([true, false, false], academic.CurrentCourses.Select(c => c.AbsenceNearLimit));   // 3/4 sınıra yakın
        Assert.Null(academic.CurrentCourses[2].AbsenceCount);              // OBİS'te devamsızlık tutulmayan ders
        Assert.True(academic.HasCurriculum);
        Assert.Equal((2, 0, 2, 1), (academic.MandatoryCount, academic.MandatoryPassed, academic.MissingMandatoryCount, academic.OverdueMandatoryCount));
    }

    [Fact]
    public async Task Appointments_are_own_not_started_and_nearest_first()
    {
        var dashboard = await GetAsync(MehmetUser);

        Assert.Equal(_seed.NearestApproved, dashboard.NextAppointment!.Id);
        Assert.Equal(2, dashboard.UpcomingCount);                          // başlamış, iptal edilmiş ve Elif'inki sayılmaz
        Assert.Equal([_seed.OpenProposal], dashboard.Proposals.Select(p => p.Id));
        Assert.Equal(1, dashboard.ProposedCount);                          // saati geçen öneri sayılmaz
        Assert.Equal(1, dashboard.PendingRequestCount);
    }

    [Fact]
    public async Task Proposals_are_limited_but_counted()
    {
        await using (var db = fixture.CreateContext())
        {
            for (var i = 0; i < 3; i++)
            {
                db.Appointments.Add(Appointment(_seed.Mehmet, _seed.A1, Today.AddDays(10 + i), new TimeOnly(9, 0), AppointmentStatus.Proposed));
            }
            await db.SaveChangesAsync();
        }

        var dashboard = await GetAsync(MehmetUser);

        Assert.Equal(4, dashboard.ProposedCount);
        Assert.Equal(3, dashboard.Proposals.Count);
        Assert.Equal(_seed.OpenProposal, dashboard.Proposals[0].Id);      // en yakını önce
    }

    [Fact]
    public async Task Document_counts_skip_corrected_and_other_students_documents()
    {
        var dashboard = await GetAsync(MehmetUser);

        Assert.Equal(1, dashboard.DocumentCorrectionCount);                // düzeltilmiş sürümü gönderilen sayılmaz
        Assert.Equal(2, dashboard.DocumentPendingCount);                   // gönderilen düzeltilmiş sürüm de incelemede
    }

    [Fact]
    public async Task Shared_notes_only_newest_first_and_limited()
    {
        var dashboard = await GetAsync(MehmetUser);

        Assert.Equal(4, dashboard.SharedNoteCount);                        // paylaşılmamış ve Elif'in notu yok
        Assert.Equal([Today.AddDays(-1), Today.AddDays(-5), Today.AddDays(-10)], dashboard.SharedNotes.Select(n => n.MeetingDate));
        Assert.DoesNotContain(dashboard.SharedNotes, n => n.Summary.Contains("PAYLASILMAYAN"));
    }

    [Fact]
    public async Task Without_active_assignment_advisor_is_empty_even_if_there_was_a_former_one()
    {
        var dashboard = await GetAsync(NoAdvisorUser);

        Assert.Null(dashboard.Advisor);
        Assert.Null(dashboard.NextAppointment);
        Assert.Empty(dashboard.SharedNotes);
        Assert.Equal(0, dashboard.DocumentCorrectionCount);
    }

    [Fact]
    public async Task Viewing_is_audited_once()
    {
        await GetAsync(MehmetUser);

        await using var db = fixture.CreateContext();
        var log = await db.AuditLogs.SingleAsync(l => l.Action == AuditActions.StudentViewed);
        Assert.Equal(_seed.Mehmet.Id.ToString(), log.EntityId);
        Assert.Equal(nameof(Student), log.EntityType);
    }

    // ---- yardımcılar ----

    private async Task<StudentDashboard> GetAsync(string userName)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, userName);
        var response = await client.GetAsync(Url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<StudentDashboard>(TestUsers.Json))!;
    }

    private static Appointment Appointment(Student student, Advisor advisor, DateOnly date, TimeOnly start, AppointmentStatus status) => new()
    {
        StudentId = student.Id, AdvisorId = advisor.Id, Date = date, StartTime = start, EndTime = start.AddMinutes(20),
        RequestedDate = date, RequestedStartTime = start, MeetingType = MeetingType.InPerson, Topic = MeetingTopic.AcademicStatus,
        Status = status, CreatedAt = DateTime.UtcNow
    };

    private static Document Document(Student student, DocumentStatus status, Document? replaces = null) => new()
    {
        Student = student, ReplacesDocument = replaces, Type = DocumentType.Petition, OriginalFileName = "belge.pdf",
        StoredFileName = Guid.NewGuid().ToString("N"), ContentType = "application/pdf", SizeBytes = 100, Status = status,
        ReviewedAt = status == DocumentStatus.Pending ? null : DateTime.UtcNow, UploadedAt = DateTime.UtcNow
    };

    private static MeetingNote Note(Student student, Advisor advisor, DateOnly date, bool shared, string summary = "Paylaşılan not") => new()
    {
        Student = student, Advisor = advisor, AuthorTitle = advisor.Title,
        AuthorFullName = $"{advisor.FirstName} {advisor.LastName}", MeetingDate = date, MeetingType = MeetingType.Online, Topic = MeetingTopic.Other,
        Summary = summary, IsSharedWithStudent = shared, CreatedAt = DateTime.UtcNow
    };

    private sealed record Seed(Student Mehmet, Advisor A1, int NearestApproved, int OpenProposal);

    /// <summary>
    /// Mehmet (A1'in öğrencisi, 3. sınıf): bu dönem 3 ders, 2 zorunlu dersli müfredat; randevu, belge ve notların her
    /// dışlama durumundan bir örnek. Elif de A1'in öğrencisi (başkasının verisi). Can'ın ataması bitmiş (danışmanı yok).
    /// </summary>
    private async Task<Seed> SeedAsync()
    {
        await using var db = fixture.CreateContext();
        var bm = new Department { Code = "BM", Name = "Bilgisayar Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var older = new Term { AcademicYear = "2025-2026", Season = TermSeason.Fall, StartDate = Today.AddDays(-420), EndDate = Today.AddDays(-300) };
        var previous = new Term { AcademicYear = "2025-2026", Season = TermSeason.Spring, StartDate = Today.AddDays(-250), EndDate = Today.AddDays(-120) };
        var current = new Term { AcademicYear = "2026-2027", Season = TermSeason.Fall, StartDate = Today.AddDays(-60), EndDate = Today.AddDays(60) };
        var math = new Course { Code = "MAT101", Name = "Matematik I", Credit = 4, Ects = 6 };
        var programming = new Course { Code = "BM102", Name = "Programlama", Credit = 4, Ects = 6 };
        var c1 = new Course { Code = "BM301", Name = "İşletim Sistemleri", Credit = 3, Ects = 4 };
        var c2 = new Course { Code = "BM305", Name = "Veritabanı", Credit = 3, Ects = 4 };
        var c3 = new Course { Code = "BM309", Name = "Seminer", Credit = 1, Ects = 3 };
        var a1 = TestData.Advisor("A1", bm);
        var a2 = TestData.Advisor("A2", bm);
        var mehmet = TestData.Student(MehmetUser, bm);
        mehmet.FirstName = "Mehmet";
        mehmet.ClassYear = 3;
        mehmet.Gpa = 1.50m;                                                 // eşiğin altında; yine de eşik bilgisi dönmez
        mehmet.TotalEcts = 90;
        var elif = TestData.Student("230201012", bm);
        var can = TestData.Student(NoAdvisorUser, bm);
        db.AddRange(bm, older, previous, current, math, programming, c1, c2, c3, a1, a2, mehmet, elif, can);

        var ended = TestData.Assignment(can, a2);
        ended.EndDate = Today.AddDays(-5);
        db.AdvisorAssignments.AddRange(TestData.Assignment(mehmet, a1), TestData.Assignment(elif, a1), ended);

        db.StudentTermResults.AddRange(
            new StudentTermResult { Student = mehmet, Term = previous, TermGpa = 1.70m, EctsEarned = 30 },
            new StudentTermResult { Student = mehmet, Term = older, TermGpa = 1.20m, EctsEarned = 30 });
        db.StudentCourseEnrollments.AddRange(
            Enrollment(mehmet, c1, current, absence: 3, limit: 4),
            Enrollment(mehmet, c2, current, absence: 0, limit: 4),
            Enrollment(mehmet, c3, current, absence: null, limit: null));
        var curriculum = new Curriculum { Department = bm, Name = "BM Lisans", GraduationEcts = 240, UpdatedAt = DateTime.UtcNow };
        curriculum.Courses.Add(new CurriculumCourse { Course = math, Semester = 1, IsMandatory = true });         // gecikmiş
        curriculum.Courses.Add(new CurriculumCourse { Course = programming, Semester = 8, IsMandatory = true });  // ileride
        db.Curricula.Add(curriculum);
        await db.SaveChangesAsync();

        var nearest = Appointment(mehmet, a1, Today.AddDays(2), new TimeOnly(10, 0), AppointmentStatus.Approved);
        var proposal = Appointment(mehmet, a1, Today.AddDays(3), new TimeOnly(11, 0), AppointmentStatus.Proposed);
        db.Appointments.AddRange(
            nearest,
            Appointment(mehmet, a1, Today.AddDays(6), new TimeOnly(10, 0), AppointmentStatus.Approved),
            Appointment(mehmet, a1, Today.AddDays(-1), new TimeOnly(10, 0), AppointmentStatus.Approved),    // başlamış
            Appointment(mehmet, a1, Today.AddDays(1), new TimeOnly(10, 0), AppointmentStatus.Cancelled),
            Appointment(elif, a1, Today.AddDays(1), new TimeOnly(9, 0), AppointmentStatus.Approved),        // başkasının
            proposal,
            Appointment(mehmet, a1, Today.AddDays(-2), new TimeOnly(11, 0), AppointmentStatus.Proposed),    // saati geçmiş
            Appointment(mehmet, a1, Today.AddDays(4), new TimeOnly(9, 0), AppointmentStatus.Pending));

        var corrected = Document(mehmet, DocumentStatus.CorrectionRequested);
        db.Documents.AddRange(
            Document(mehmet, DocumentStatus.CorrectionRequested),
            corrected,
            Document(mehmet, DocumentStatus.Pending, replaces: corrected),
            Document(mehmet, DocumentStatus.Pending),
            Document(mehmet, DocumentStatus.Reviewed),
            Document(elif, DocumentStatus.CorrectionRequested),
            Document(elif, DocumentStatus.Pending));

        db.MeetingNotes.AddRange(
            Note(mehmet, a1, Today.AddDays(-1), shared: true),
            Note(mehmet, a1, Today.AddDays(-3), shared: false, summary: "PAYLASILMAYAN"),
            Note(mehmet, a1, Today.AddDays(-5), shared: true),
            Note(mehmet, a2, Today.AddDays(-10), shared: true),
            Note(mehmet, a2, Today.AddDays(-20), shared: true),
            Note(elif, a1, Today.AddDays(-2), shared: true));
        await db.SaveChangesAsync();

        await TestUsers.CreateAsync(fixture.Factory, MehmetUser, Roles.Student, studentId: mehmet.Id);
        await TestUsers.CreateAsync(fixture.Factory, NoAdvisorUser, Roles.Student, studentId: can.Id);
        await TestUsers.CreateAsync(fixture.Factory, AdvisorA1, Roles.Advisor, advisorId: a1.Id);
        await TestUsers.CreateAsync(fixture.Factory, "bolum.admin", Roles.DepartmentAdmin, departmentId: bm.Id);
        await TestUsers.CreateAsync(fixture.Factory, "sistem.admin", Roles.SystemAdmin);

        return new Seed(mehmet, a1, nearest.Id, proposal.Id);
    }

    private static StudentCourseEnrollment Enrollment(Student student, Course course, Term term, int? absence, int? limit) => new()
    {
        Student = student, Course = course, Term = term, Status = EnrollmentStatus.Enrolled, AttemptNumber = 1,
        AbsenceCount = absence, AbsenceLimit = limit
    };
}
