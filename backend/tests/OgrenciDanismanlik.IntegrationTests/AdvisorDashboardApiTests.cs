using System.Net;
using System.Net.Http.Json;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Dashboard;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>Danışman paneli (rapor Senaryo 1 ve 6): yetki, sayılar, dikkat listesi sırası ve planlanan görüşmeler.</summary>
[Collection(DatabaseCollection.Name)]
public class AdvisorDashboardApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string AdvisorA1 = "ayse.kaya";
    private const string AdvisorA2 = "veli.demir";
    private const string StudentUser = "220201034";
    private const string BmAdmin = "bolum.admin";
    private const string Url = "/api/advisor/dashboard";

    private static readonly DateOnly Today = TestClock.Today;
    private Seed _seed = null!;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        _seed = await SeedAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [InlineData(StudentUser)]
    [InlineData(BmAdmin)]
    [InlineData("sistem.admin")]
    public async Task Only_advisors_can_see_the_dashboard(string userName)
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
    public async Task Counts_only_own_active_students()
    {
        var dashboard = await GetAsync(AdvisorA1);

        // A1'in 10 aktif öğrencisi; pasif öğrenci, ataması biten öğrenci ve A2'nin öğrencisi sayılmaz
        Assert.Equal("Ayşe", dashboard.AdvisorFirstName);
        Assert.Equal(Today, dashboard.Today);
        Assert.Equal(10, dashboard.StudentCount);
        Assert.Equal((1, 4), (dashboard.MinClassYear, dashboard.MaxClassYear));
        Assert.Equal(7, dashboard.AttentionCount);
        Assert.Equal(
            [AlertType.LowGpa, AlertType.AbsenceNearLimit, AlertType.CourseRepeat, AlertType.MissingMandatoryCourses],
            dashboard.AttentionAlertTypes);
        var all = dashboard.AttentionStudents.Select(s => s.Id).ToList();
        Assert.DoesNotContain(_seed.Inactive.Id, all);
        Assert.DoesNotContain(_seed.Reassigned.Id, all);
        Assert.DoesNotContain(_seed.OtherAdvisors.Id, all);

        // A2 yalnızca kendi öğrencilerini görür (yeniden atanan öğrenci artık onun)
        var other = await GetAsync(AdvisorA2);
        Assert.Equal(2, other.StudentCount);
        Assert.Equal(2, other.AttentionCount);
    }

    [Fact]
    public async Task Attention_count_matches_student_list_filter()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        var dashboard = (await client.GetFromJsonAsync<AdvisorDashboard>(Url, TestUsers.Json))!;
        var list = (await client.GetFromJsonAsync<PagedResult<StudentListItem>>("/api/students?status=attention", TestUsers.Json))!;

        Assert.Equal(list.TotalCount, dashboard.AttentionCount);
    }

    [Fact]
    public async Task Attention_list_puts_undiscussed_alerts_first_and_shows_five()
    {
        var dashboard = await GetAsync(AdvisorA1);

        // 1) görüşülmemiş uyarısı olanlar, sayısı çoktan aza: Ali (3), Can (2), Berk (1)
        // 2) yalnızca görüşülmüş uyarısı / takip işareti olanlar, son görüşme eskiden yeniye: Deniz (görüşme yok), Ece (20 gün önce)
        Assert.Equal(
            [_seed.Ali.Id, _seed.Can.Id, _seed.Berk.Id, _seed.Deniz.Id, _seed.Ece.Id],
            dashboard.AttentionStudents.Select(s => s.Id));

        var ali = dashboard.AttentionStudents[0];
        Assert.Null(ali.LastMeetingDate);
        Assert.Equal([AlertType.LowGpa, AlertType.AbsenceNearLimit], ali.Alerts.Select(a => a.Type));
        Assert.Equal(1.84m, ali.Alerts[0].Gpa);
        Assert.Equal((2, 2), (ali.Alerts[1].Count, ali.Alerts[1].UndiscussedCount));

        var berk = dashboard.AttentionStudents[2];
        Assert.Equal(Today.AddDays(-10), berk.LastMeetingDate);
        Assert.Equal(2, berk.Alerts.Single().MaxAttempt);

        // Can: ders tekrarı (3. alış) ana rozet, eksik ders sayısı müfredattan canlı hesaplanır (MAT101)
        var can = dashboard.AttentionStudents[1];
        Assert.Equal([AlertType.CourseRepeat, AlertType.MissingMandatoryCourses], can.Alerts.Select(a => a.Type));
        Assert.Equal(3, can.Alerts[0].MaxAttempt);
        Assert.Equal(1, can.Alerts[1].MissingCount);

        // Deniz: yalnızca görüşülmüş GANO uyarısı
        var deniz = dashboard.AttentionStudents[3];
        Assert.Equal((AlertType.LowGpa, 0), (deniz.Alerts.Single().Type, deniz.Alerts.Single().UndiscussedCount));

        // Ece: yalnızca takip işareti
        var ece = dashboard.AttentionStudents[4];
        Assert.Empty(ece.Alerts);
        Assert.True(ece.RequiresFollowUp);
    }

    [Fact]
    public async Task Planned_meetings_show_overdue_first_and_use_only_the_latest_note()
    {
        var dashboard = await GetAsync(AdvisorA1);

        // Ece (3 gün önce, gecikti), Gül (bugün), Fatih (5 gün sonra). Hakan'ın eski notundaki takip işareti sayılmaz.
        Assert.Equal(3, dashboard.FollowUpCount);
        Assert.Equal(1, dashboard.OverdueFollowUpCount);
        Assert.Equal(3, dashboard.PlannedCount);
        Assert.Equal(
            [(_seed.Ece.Id, Today.AddDays(-3), true), (_seed.Gul.Id, Today, false), (_seed.Fatih.Id, Today.AddDays(5), false)],
            dashboard.PlannedMeetings.Select(m => (m.StudentId, m.NextMeetingDate, m.IsOverdue)));
        Assert.DoesNotContain(_seed.Hakan.Id, dashboard.AttentionStudents.Select(s => s.Id));
    }

    [Fact]
    public async Task Resolved_alerts_do_not_count()
    {
        var dashboard = await GetAsync(AdvisorA1);

        Assert.DoesNotContain(_seed.Irmak.Id, dashboard.AttentionStudents.Select(s => s.Id));
        Assert.Equal(7, dashboard.AttentionCount);   // Irmak'ın tek uyarısı kapanmış
    }

    private async Task<AdvisorDashboard> GetAsync(string userName)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, userName);
        var response = await client.GetAsync(Url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AdvisorDashboard>(TestUsers.Json))!;
    }

    private sealed record Seed(
        Student Ali, Student Berk, Student Can, Student Deniz, Student Ece, Student Fatih, Student Gul, Student Hakan, Student Irmak,
        Student Inactive, Student Reassigned, Student OtherAdvisors);

    /// <summary>
    /// A1'in aktif öğrencileri (10):
    /// Ali (3. sınıf): görüşülmemiş GANO + iki derste devamsızlık uyarısı, görüşme yok.
    /// Berk (4): görüşülmemiş ders tekrarı (2. alış), son görüşme 10 gün önce.
    /// Can (2): görüşülmemiş ders tekrarı (3. alış) + eksik zorunlu ders (MAT101), son görüşme 30 gün önce.
    /// Deniz (1): yalnızca görüşülmüş GANO uyarısı. Ece / Gül / Fatih: yalnızca takip işareti (3 gün önce / bugün / 5 gün sonra).
    /// Hakan: eski notta takip var, en son notta yok. Irmak: kapanmış uyarı. Jale: hiçbir şey.
    /// Sayılmayanlar: pasif öğrenci, A2'ye yeniden atanmış öğrenci (ikisinin de açık uyarısı var); A2'nin öğrencisi.
    /// </summary>
    private async Task<Seed> SeedAsync()
    {
        await using var db = fixture.CreateContext();
        var bm = new Department { Code = "BM", Name = "Bilgisayar Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var previous = new Term { AcademicYear = "2025-2026", Season = TermSeason.Spring, StartDate = Today.AddDays(-200), EndDate = Today.AddDays(-40) };
        var current = new Term { AcademicYear = "2026-2027", Season = TermSeason.Fall, StartDate = Today.AddDays(-20), EndDate = Today.AddDays(60) };
        var math = new Course { Code = "MAT101", Name = "Matematik I", Credit = 4, Ects = 6 };
        var databases = new Course { Code = "BM305", Name = "Veritabanı Yönetim Sistemleri", Credit = 4, Ects = 6 };
        var networks = new Course { Code = "BM309", Name = "Bilgisayar Ağları", Credit = 3, Ects = 5 };
        var a1 = TestData.Advisor("A1", bm);
        a1.FirstName = "Ayşe";
        var a2 = TestData.Advisor("A2", bm);

        var ali = Student("220201034", "Ali", bm, 3, 1.84m);
        var berk = Student("210201001", "Berk", bm, 4);
        var can = Student("240201002", "Can", bm, 2);
        var deniz = Student("250201003", "Deniz", bm, 1, 1.90m);
        var ece = Student("230201004", "Ece", bm, 2);
        var fatih = Student("230201005", "Fatih", bm, 2);
        var gul = Student("230201006", "Gül", bm, 2);
        var hakan = Student("230201007", "Hakan", bm, 2);
        var irmak = Student("230201008", "Irmak", bm, 2);
        var jale = Student("230201009", "Jale", bm, 2);
        var inactive = Student("190201010", "Kaan", bm, 4);
        inactive.IsActive = false;
        var reassigned = Student("230201011", "Lale", bm, 2);
        var others = Student("230201012", "Mert", bm, 2);

        db.AddRange(bm, previous, current, math, databases, networks, a1, a2,
            ali, berk, can, deniz, ece, fatih, gul, hakan, irmak, jale, inactive, reassigned, others);
        foreach (var s in new[] { ali, berk, can, deniz, ece, fatih, gul, hakan, irmak, jale, inactive })
        {
            db.AdvisorAssignments.Add(TestData.Assignment(s, a1));
        }
        var ended = TestData.Assignment(reassigned, a1);
        ended.EndDate = Today.AddDays(-5);
        db.AdvisorAssignments.AddRange(ended, TestData.Assignment(reassigned, a2), TestData.Assignment(others, a2));

        // MAT101 bu dönem açık (Ali alıyor); Can (2. sınıf, 3. yarıyıl) geçemediği MAT101'i almıyor
        db.StudentCourseEnrollments.AddRange(
            Enrollment(ali, math, current, 1), Enrollment(ali, networks, current, 1), Enrollment(ali, databases, current, 1),
            Enrollment(berk, databases, current, 2),
            Enrollment(can, databases, current, 3),
            new StudentCourseEnrollment { Student = can, Course = math, Term = previous, Status = EnrollmentStatus.Failed, AttemptNumber = 1 });
        var curriculum = new Curriculum { Department = bm, Name = "BM Lisans", GraduationEcts = 240, UpdatedAt = DateTime.UtcNow };
        curriculum.Courses.Add(new CurriculumCourse { Course = math, Semester = 1, IsMandatory = true });
        db.Curricula.Add(curriculum);
        await db.SaveChangesAsync();

        db.Alerts.AddRange(
            Alert(ali, AlertType.LowGpa, current),
            Alert(ali, AlertType.AbsenceNearLimit, current, networks),
            Alert(ali, AlertType.AbsenceNearLimit, current, databases),
            Alert(berk, AlertType.CourseRepeat, current, databases),
            Alert(can, AlertType.CourseRepeat, current, databases),
            Alert(can, AlertType.MissingMandatoryCourses, current),
            Alert(deniz, AlertType.LowGpa, current, discussed: true),
            Alert(irmak, AlertType.LowGpa, current, resolved: true),
            Alert(inactive, AlertType.LowGpa, current),
            Alert(reassigned, AlertType.LowGpa, current),
            Alert(others, AlertType.LowGpa, current));
        db.MeetingNotes.AddRange(
            Note(berk, a1, Today.AddDays(-10)),
            Note(can, a1, Today.AddDays(-30)),
            Note(ece, a1, Today.AddDays(-20), followUp: Today.AddDays(-3)),
            Note(gul, a1, Today.AddDays(-15), followUp: Today),
            Note(fatih, a1, Today.AddDays(-12), followUp: Today.AddDays(5)),
            Note(hakan, a1, Today.AddDays(-40), followUp: Today.AddDays(-30)),
            Note(hakan, a1, Today.AddDays(-25)));
        await db.SaveChangesAsync();

        await TestUsers.CreateAsync(fixture.Factory, AdvisorA1, Roles.Advisor, advisorId: a1.Id);
        await TestUsers.CreateAsync(fixture.Factory, AdvisorA2, Roles.Advisor, advisorId: a2.Id);
        await TestUsers.CreateAsync(fixture.Factory, StudentUser, Roles.Student, studentId: ali.Id);
        await TestUsers.CreateAsync(fixture.Factory, BmAdmin, Roles.DepartmentAdmin, departmentId: bm.Id);
        await TestUsers.CreateAsync(fixture.Factory, "sistem.admin", Roles.SystemAdmin);

        return new Seed(ali, berk, can, deniz, ece, fatih, gul, hakan, irmak, inactive, reassigned, others);
    }

    private static Student Student(string number, string firstName, Department department, int classYear, decimal gpa = 2.50m)
    {
        var student = TestData.Student(number, department);
        student.FirstName = firstName;
        student.ClassYear = classYear;
        student.Gpa = gpa;
        return student;
    }

    private static StudentCourseEnrollment Enrollment(Student student, Course course, Term term, int attempt) => new()
    {
        Student = student, Course = course, Term = term, Status = EnrollmentStatus.Enrolled, AttemptNumber = attempt,
        AbsenceCount = 0, AbsenceLimit = 4
    };

    private static Alert Alert(Student student, AlertType type, Term term, Course? course = null, bool discussed = false, bool resolved = false) => new()
    {
        StudentId = student.Id, Type = type, TermId = term.Id, CourseId = course?.Id, CreatedAt = DateTime.UtcNow.AddDays(-1),
        DiscussedAt = discussed ? DateTime.UtcNow : null, ResolvedAt = resolved ? DateTime.UtcNow : null
    };

    private static MeetingNote Note(Student student, Advisor advisor, DateOnly date, DateOnly? followUp = null) => new()
    {
        StudentId = student.Id, AdvisorId = advisor.Id, AuthorTitle = advisor.Title,
        AuthorFullName = $"{advisor.FirstName} {advisor.LastName}", MeetingDate = date, MeetingType = MeetingType.InPerson,
        Topic = MeetingTopic.AcademicStatus, Summary = $"Not {date}", RequiresFollowUp = followUp is not null,
        NextMeetingDate = followUp, CreatedAt = DateTime.UtcNow
    };
}
