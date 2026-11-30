using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.IntegrationTests;

[Collection(DatabaseCollection.Name)]
public class StudentsApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private Seed _seed = null!;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        _seed = await SeedAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Advisor_lists_own_active_students_in_turkish_alphabetical_order()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "ayse.kaya");

        var page = await GetListAsync(client, "/api/students");

        // Türkçe alfabe: S < Ş (Latin kurallarıyla "Şen" "Sezer"den önce gelirdi). Pasif öğrenci ve A2'nin öğrencisi yok
        Assert.Equal(["Işık", "Sezer", "Şen", "Yılmaz"], page.Items.Select(s => s.LastName));
        Assert.Equal(4, page.TotalCount);
        Assert.All(page.Items, s => Assert.Equal("Dr. Öğr. Üyesi Test A1", s.AdvisorName));
    }

    [Theory]
    [InlineData("ışık", "Işık")]              // Türkçe ı/I eşleşmesi
    [InlineData("IŞIK", "Işık")]
    [InlineData("mehmet yılmaz", "Yılmaz")]   // ad + soyad birlikte
    [InlineData("220201034", "Yılmaz")]       // öğrenci no
    public async Task Search_matches_turkish_names_and_student_numbers(string search, string expectedLastName)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "ayse.kaya");

        var page = await GetListAsync(client, $"/api/students?search={Uri.EscapeDataString(search)}");

        Assert.Equal([expectedLastName], page.Items.Select(s => s.LastName));
    }

    [Fact]
    public async Task Filters_and_paging_work()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "ayse.kaya");

        Assert.Equal(["Yılmaz"], (await GetListAsync(client, "/api/students?gpaMax=1.99")).Items.Select(s => s.LastName));
        Assert.Equal(["Sezer", "Yılmaz"], (await GetListAsync(client, "/api/students?classYear=3")).Items.Select(s => s.LastName));
        Assert.Contains("Öztürk", (await GetListAsync(client, "/api/students?includeInactive=true")).Items.Select(s => s.LastName));

        var secondPage = await GetListAsync(client, "/api/students?page=2&pageSize=3");
        Assert.Equal(4, secondPage.TotalCount);
        Assert.Equal(["Yılmaz"], secondPage.Items.Select(s => s.LastName));
    }

    [Fact]
    public async Task Obis_status_and_can_graduate_filters_use_obis_data_and_combine()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "ayse.kaya");

        Assert.Equal(["Işık"], (await GetListAsync(client, "/api/students?obisStatus=Erasmus")).Items.Select(s => s.LastName));
        Assert.Equal(["Şen"], (await GetListAsync(client, "/api/students?obisStatus=frozen")).Items.Select(s => s.LastName));
        Assert.Equal(["Işık", "Sezer"], (await GetListAsync(client, "/api/students?canGraduate=true")).Items.Select(s => s.LastName));
        // Durum ve "mezun olabilir" birlikte: aktif ve mezun olabilir yalnızca Sezer
        Assert.Equal(["Sezer"], (await GetListAsync(client, "/api/students?obisStatus=Active&canGraduate=true")).Items.Select(s => s.LastName));
        // Takip filtresi (attention/normal) öğrenim durumundan bağımsız çalışmaya devam eder
        Assert.Equal(4, (await GetListAsync(client, "/api/students?status=normal")).TotalCount
            + (await GetListAsync(client, "/api/students?status=attention")).TotalCount);

        var item = (await GetListAsync(client, "/api/students?obisStatus=Erasmus")).Items.Single();
        Assert.Equal((StudentStatus.Erasmus, true), (item.Status, item.CanGraduate));
    }

    [Theory]
    [InlineData("/api/students?sort=bilinmeyen")]
    [InlineData("/api/students?gpaMin=3&gpaMax=2")]
    [InlineData("/api/students?obisStatus=Bilinmeyen")]
    [InlineData("/api/students?obisStatus=99")]
    public async Task Invalid_list_parameters_return_400(string url)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "ayse.kaya");

        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Detail_returns_obis_information_for_design_screen()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "ayse.kaya");

        var detail = (await client.GetFromJsonAsync<StudentDetail>($"/api/students/{_seed.Mehmet.Id}", TestUsers.Json))!;

        Assert.Equal("220201034", detail.StudentNumber);
        Assert.Equal("Bilgisayar Mühendisliği", detail.DepartmentName);
        Assert.Equal(1.84m, detail.Gpa);
        Assert.Equal(1.62m, detail.LastTermGpa);
        Assert.Equal(240, detail.GraduationEcts);
        Assert.Equal([1.50m, 1.62m], detail.TermResults.Select(r => r.TermGpa));      // kronolojik
        Assert.Equal(11, detail.CurrentTermEcts);
        Assert.Equal(DateTimeKind.Utc, detail.ObisLastSyncedAt!.Value.Kind);        // JSON'da "Z" ile döner
        Assert.Equal("A1", detail.Advisor!.LastName);

        var repeat = Assert.Single(detail.CurrentCourses, c => c.Code == "BM305");
        Assert.True(repeat.IsRepeat);
        var absence = Assert.Single(detail.CurrentCourses, c => c.Code == "BM311");
        Assert.Equal((3, 4), (absence.AbsenceCount, absence.AbsenceLimit));
    }

    [Fact]
    public async Task Viewing_detail_is_audited()
    {
        var advisorUser = _seed.AdvisorUserId;
        var client = await TestUsers.ClientForAsync(fixture.Factory, "ayse.kaya");

        await client.GetAsync($"/api/students/{_seed.Mehmet.Id}");

        await using var db = fixture.CreateContext();
        Assert.True(await db.AuditLogs.AnyAsync(l =>
            l.Action == AuditActions.StudentViewed && l.UserId == advisorUser && l.EntityId == _seed.Mehmet.Id.ToString()));
    }

    [Fact]
    public async Task Advisor_cannot_open_other_advisors_student_and_unknown_student_is_404()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "ayse.kaya");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/students/{_seed.OtherAdvisorsStudent.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/students/{_seed.OtherAdvisorsStudent.Id}/transcript")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/students/999999")).StatusCode);
    }

    [Fact]
    public async Task Student_sees_only_own_record()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "220201034");

        Assert.Equal(["Yılmaz"], (await GetListAsync(client, "/api/students")).Items.Select(s => s.LastName));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/students/{_seed.Mehmet.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/students/{_seed.OtherAdvisorsStudent.Id}")).StatusCode);
    }

    [Fact]
    public async Task Department_admin_sees_whole_department_with_the_same_data_as_advisors()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");

        var page = await GetListAsync(client, "/api/students");

        Assert.Equal(5, page.TotalCount);                                   // BM'nin tüm aktif öğrencileri (her danışmanın), EE yok
        Assert.All(page.Items, s => Assert.NotNull(s.Gpa));
        Assert.All(page.Items, s => Assert.NotNull(s.TotalEcts));
        Assert.All(page.Items, s => Assert.NotNull(s.AdvisorName));
        Assert.All(page.Items, s => Assert.NotNull(s.RequiresAttention));
        Assert.Equal(["Yılmaz"], (await GetListAsync(client, "/api/students?gpaMax=1.99")).Items.Select(s => s.LastName));
        Assert.Equal(["Işık"], (await GetListAsync(client, "/api/students?obisStatus=Erasmus")).Items.Select(s => s.LastName));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/students?sort=gpa&status=attention")).StatusCode);

        // Detay: kendi bölümündeki her öğrenci (başka danışmanınki dahil) açılır, başka bölümünki açılmaz
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/students/{_seed.Mehmet.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/students/{_seed.OtherAdvisorsStudent.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/students/{_seed.OtherDepartmentStudent.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/students/999999")).StatusCode);
    }

    [Fact]
    public async Task System_admin_cannot_access_student_endpoints()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "sistem.admin");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/students")).StatusCode);
    }

    [Fact]
    public async Task Transcript_groups_courses_by_term()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "ayse.kaya");

        var transcript = (await client.GetFromJsonAsync<Transcript>($"/api/students/{_seed.Mehmet.Id}/transcript", TestUsers.Json))!;

        Assert.Equal(3, transcript.Terms.Count);
        var first = transcript.Terms[0];
        Assert.Equal(1.50m, first.TermGpa);
        var failed = Assert.Single(first.Courses);
        Assert.Equal(("BM305", "FF", EnrollmentStatus.Failed), (failed.Code, failed.LetterGrade, failed.Status));
        Assert.Equal(2, transcript.Terms[^1].Courses.Count);                 // bu dönem
    }

    private static async Task<PagedResult<StudentListItem>> GetListAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PagedResult<StudentListItem>>(TestUsers.Json))!;
    }

    private sealed record Seed(Student Mehmet, Student OtherAdvisorsStudent, Student OtherDepartmentStudent, string AdvisorUserId);

    /// <summary>
    /// BM: A1'in öğrencileri Yılmaz (GANO 1.84), Işık (Erasmus, mezun olabilir), Şen (kayıt dondurmuş),
    /// Sezer (aktif, mezun olabilir) + pasif Öztürk; A2'nin öğrencisi Arslan. EE: bir öğrenci.
    /// Dönemler bugünün tarihine göre kurulur (son dönem bugünü içerir).
    /// </summary>
    private async Task<Seed> SeedAsync()
    {
        await using var db = fixture.CreateContext();
        var bm = new Department { Code = "BM", Name = "Bilgisayar Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var ee = new Department { Code = "EE", Name = "Elektrik-Elektronik Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var a1 = TestData.Advisor("A1", bm);
        var a2 = TestData.Advisor("A2", bm);

        Student NewStudent(string number, string first, string last, int classYear, decimal gpa, Department department, bool active = true)
        {
            var s = TestData.Student(number, department);
            (s.FirstName, s.LastName, s.ClassYear, s.Gpa, s.IsActive) = (first, last, classYear, gpa, active);
            return s;
        }

        var mehmet = NewStudent("220201034", "Mehmet", "Yılmaz", 3, 1.84m, bm);
        var students = new[]
        {
            mehmet,
            NewStudent("230201012", "Elif", "Işık", 2, 3.10m, bm),
            NewStudent("210201045", "Ahmet", "Şen", 4, 2.40m, bm),
            NewStudent("220201077", "Burak", "Sezer", 3, 2.75m, bm),
            NewStudent("200201003", "Can", "Öztürk", 4, 2.90m, bm, active: false)
        };
        (students[1].Status, students[1].CanGraduate) = (StudentStatus.Erasmus, true);
        students[2].Status = StudentStatus.Frozen;
        students[3].CanGraduate = true;
        var other = NewStudent("220201112", "Zeynep", "Arslan", 3, 2.90m, bm);
        var eeStudent = NewStudent("220301001", "Ali", "Kara", 3, 3.00m, ee);

        db.AddRange(students);
        db.AddRange(other, eeStudent, a1, a2);
        db.AdvisorAssignments.AddRange(students.Select(s => TestData.Assignment(s, a1)));
        db.AdvisorAssignments.Add(TestData.Assignment(other, a2));

        var today = TestClock.Today;
        var older = new Term { AcademicYear = "2024-2025", Season = TermSeason.Fall, StartDate = today.AddDays(-400), EndDate = today.AddDays(-280) };
        var previous = new Term { AcademicYear = "2024-2025", Season = TermSeason.Spring, StartDate = today.AddDays(-250), EndDate = today.AddDays(-130) };
        var current = new Term { AcademicYear = "2025-2026", Season = TermSeason.Fall, StartDate = today.AddDays(-30), EndDate = today.AddDays(60) };
        var bm305 = new Course { Code = "BM305", Name = "Veritabanı Yönetim Sistemleri", Credit = 4, Ects = 6 };
        var bm309 = new Course { Code = "BM309", Name = "Bilgisayar Ağları", Credit = 3, Ects = 5 };

        db.StudentTermResults.AddRange(
            new StudentTermResult { Student = mehmet, Term = older, TermGpa = 1.50m, EctsEarned = 0 },
            new StudentTermResult { Student = mehmet, Term = previous, TermGpa = 1.62m, EctsEarned = 20 });
        db.StudentCourseEnrollments.AddRange(
            new StudentCourseEnrollment { Student = mehmet, Course = bm305, Term = older, LetterGrade = "FF", Status = EnrollmentStatus.Failed, AttemptNumber = 1 },
            new StudentCourseEnrollment { Student = mehmet, Course = bm309, Term = previous, LetterGrade = "DD", Status = EnrollmentStatus.Passed, AttemptNumber = 1 },
            new StudentCourseEnrollment { Student = mehmet, Course = bm305, Term = current, Status = EnrollmentStatus.Enrolled, AttemptNumber = 2, AbsenceCount = 1, AbsenceLimit = 4 },
            new StudentCourseEnrollment { Student = mehmet, Course = new Course { Code = "BM311", Name = "Yazılım Mühendisliği", Credit = 3, Ects = 5 }, Term = current, Status = EnrollmentStatus.Enrolled, AttemptNumber = 1, AbsenceCount = 3, AbsenceLimit = 4 });
        db.SyncRuns.Add(new SyncRun { Source = "Test", StartedAt = DateTime.UtcNow, FinishedAt = DateTime.UtcNow, Succeeded = true });
        await db.SaveChangesAsync();

        var advisorUser = await TestUsers.CreateAsync(fixture.Factory, "ayse.kaya", Roles.Advisor, advisorId: a1.Id);
        await TestUsers.CreateAsync(fixture.Factory, "220201034", Roles.Student, studentId: mehmet.Id);
        await TestUsers.CreateAsync(fixture.Factory, "bolum.admin", Roles.DepartmentAdmin, departmentId: bm.Id);
        await TestUsers.CreateAsync(fixture.Factory, "sistem.admin", Roles.SystemAdmin);

        return new Seed(mehmet, other, eeStudent, advisorUser.Id);
    }
}
