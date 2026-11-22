using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OgrenciDanismanlik.Application.Alerts;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Curricula;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>Müfredat yönetimi, eksik zorunlu dersler ve eksik ders uyarısı (rapor F8, Bölüm 11).</summary>
[Collection(DatabaseCollection.Name)]
public class CurriculumApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string AdvisorA1 = "ayse.kaya";
    private const string AdvisorA2 = "veli.demir";
    private const string StudentUser = "220201034";
    private const string NewcomerUser = "260201041";
    private const string BmAdmin = "bolum.admin";
    private const string EeAdmin = "ee.admin";

    private static readonly DateOnly Today = TestClock.Today;
    private Seed _seed = null!;

    public async Task InitializeAsync() => await fixture.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Department_admin_creates_curriculum_and_manages_courses()
    {
        _seed = await SeedAsync(TermSeason.Fall);
        var admin = await TestUsers.ClientForAsync(fixture.Factory, BmAdmin);

        var empty = (await admin.GetFromJsonAsync<CurriculumDetail>("/api/curriculum", TestUsers.Json))!;
        Assert.False(empty.Exists);
        Assert.Equal("Bilgisayar Mühendisliği Lisans Programı", empty.Name);

        // Müfredat kaydedilmeden ders eklenemez
        Assert.Equal(HttpStatusCode.BadRequest, (await AddAsync(admin, _seed.Math.Id, 1, true)).StatusCode);

        var saved = await admin.PutAsJsonAsync("/api/curriculum", new CurriculumRequest("  BM Lisans 2022  ", 240), TestUsers.Json);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal("BM Lisans 2022", (await saved.Content.ReadFromJsonAsync<CurriculumDetail>(TestUsers.Json))!.Name);

        var added = await AddAsync(admin, _seed.Math.Id, 1, true);
        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        var item = (await added.Content.ReadFromJsonAsync<CurriculumCourseItem>(TestUsers.Json))!;
        Assert.Equal(("MAT101", "Matematik I", 6), (item.Code, item.Name, item.Ects));     // ders bilgisi OBİS kataloğundan

        Assert.Equal(HttpStatusCode.BadRequest, (await AddAsync(admin, _seed.Math.Id, 2, true)).StatusCode);    // aynı ders iki kez
        Assert.Equal(HttpStatusCode.NotFound, (await AddAsync(admin, 999_999, 1, true)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await AddAsync(admin, _seed.Digital.Id, 13, true)).StatusCode);  // yarıyıl 1–12

        var updated = await admin.PutAsJsonAsync($"/api/curriculum/courses/{item.Id}", new CurriculumCourseUpdateRequest(2, false), TestUsers.Json);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal((2, false), ((await updated.Content.ReadFromJsonAsync<CurriculumCourseItem>(TestUsers.Json))!) is var u ? (u.Semester, u.IsMandatory) : default);

        var search = (await admin.GetFromJsonAsync<List<CourseSearchItem>>("/api/courses?search=mat", TestUsers.Json))!;
        Assert.True(Assert.Single(search).InCurriculum);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/curriculum/courses/{item.Id}")).StatusCode);
        Assert.Empty((await admin.GetFromJsonAsync<CurriculumDetail>("/api/curriculum", TestUsers.Json))!.Courses);

        await using var db = fixture.CreateContext();
        Assert.True(await db.AuditLogs.AnyAsync(l => l.EntityType == nameof(Curriculum)));
        Assert.Equal(3, await db.AuditLogs.CountAsync(l => l.EntityType == nameof(CurriculumCourse)));   // ekle, güncelle, sil
    }

    [Fact]
    public async Task Other_department_cannot_change_curriculum_and_other_roles_are_forbidden()
    {
        _seed = await SeedAsync(TermSeason.Fall, withCurriculum: true);
        var ee = await TestUsers.ClientForAsync(fixture.Factory, EeAdmin);
        var bmCourseId = _seed.CurriculumCourseIds["MAT101"];

        Assert.False((await ee.GetFromJsonAsync<CurriculumDetail>("/api/curriculum", TestUsers.Json))!.Exists);   // kendi bölümü
        Assert.Equal(HttpStatusCode.NotFound,
            (await ee.PutAsJsonAsync($"/api/curriculum/courses/{bmCourseId}", new CurriculumCourseUpdateRequest(3, true), TestUsers.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ee.DeleteAsync($"/api/curriculum/courses/{bmCourseId}")).StatusCode);

        foreach (var user in new[] { AdvisorA1, StudentUser, "sistem.admin" })
        {
            var client = await TestUsers.ClientForAsync(fixture.Factory, user);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/curriculum")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/courses")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await AddAsync(client, _seed.Digital.Id, 3, true)).StatusCode);
        }
        await using var db = fixture.CreateContext();
        Assert.Equal(4, await db.CurriculumCourses.CountAsync());    // tohumdaki 4 ders olduğu gibi
    }

    [Fact]
    public async Task Advisor_and_student_see_missing_mandatory_courses()
    {
        _seed = await SeedAsync(TermSeason.Fall, withCurriculum: true);

        foreach (var user in new[] { AdvisorA1, StudentUser })
        {
            var client = await TestUsers.ClientForAsync(fixture.Factory, user);
            var progress = (await client.GetFromJsonAsync<CurriculumProgress>(ProgressUrl(_seed.Mehmet), TestUsers.Json))!;

            Assert.True(progress.HasCurriculum);
            Assert.Equal((3, 1, 5), (progress.MandatoryCount, progress.MandatoryPassed, progress.CurrentSemester));
            Assert.Collection(progress.Missing,
                m => Assert.Equal(("MAT101", MissingCourseStatus.Failed, true), (m.Code, m.Status, m.IsOverdue)),
                m => Assert.Equal(("BM305", MissingCourseStatus.EnrolledNow, false), (m.Code, m.Status, m.IsOverdue)));
        }

        // Başka danışman, bölüm yetkilisi ve başka bir öğrenci Mehmet'in eksik derslerini göremez
        foreach (var user in new[] { AdvisorA2, BmAdmin, NewcomerUser })
        {
            var client = await TestUsers.ClientForAsync(fixture.Factory, user);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(ProgressUrl(_seed.Mehmet))).StatusCode);
        }
    }

    [Fact]
    public async Task Without_curriculum_progress_is_empty_and_graduation_ects_falls_back()
    {
        _seed = await SeedAsync(TermSeason.Fall);
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        var progress = (await client.GetFromJsonAsync<CurriculumProgress>(ProgressUrl(_seed.Mehmet), TestUsers.Json))!;

        Assert.False(progress.HasCurriculum);
        Assert.Empty(progress.Missing);
        Assert.Equal(240, progress.GraduationEcts);
    }

    [Fact]
    public async Task Graduation_ects_comes_from_curriculum_in_detail_and_list()
    {
        _seed = await SeedAsync(TermSeason.Fall, withCurriculum: true, graduationEcts: 250);
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        Assert.Equal(250, (await client.GetFromJsonAsync<StudentDetail>($"/api/students/{_seed.Mehmet.Id}", TestUsers.Json))!.GraduationEcts);
        var list = (await client.GetFromJsonAsync<PagedResult<StudentListItem>>("/api/students", TestUsers.Json))!;
        Assert.All(list.Items, i => Assert.Equal(250, i.GraduationEcts));
    }

    [Fact]
    public async Task Missing_course_alert_needs_the_course_to_be_offered_this_term()
    {
        _seed = await SeedAsync(TermSeason.Fall, withCurriculum: true);

        // Dönem başı: MAT101 bu dönem henüz kimse tarafından alınmıyor → açık sayılmaz, uyarı yok
        await EvaluateAsync();
        Assert.False(await HasMissingAlertAsync(_seed.Mehmet));

        // Bir öğrenci MAT101'e kaydolunca ders açılmış sayılır; Mehmet geride kalan bu dersi almıyor → uyarı
        await AddCurrentEnrollmentAsync(_seed.Newcomer, _seed.Math);
        await EvaluateAsync();
        Assert.True(await HasMissingAlertAsync(_seed.Mehmet));
        Assert.False(await HasMissingAlertAsync(_seed.Newcomer));        // ders onun yarıyılında, geride değil

        var advisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        var alerts = (await advisor.GetFromJsonAsync<StudentAlerts>($"/api/students/{_seed.Mehmet.Id}/alerts", TestUsers.Json))!;
        Assert.Equal(["MAT101"], alerts.Items.Single(a => a.Type == AlertType.MissingMandatoryCourses).MissingCourseCodes);

        // Eşik 2: tek geride kalan ders artık uyarı üretmez
        var admin = await TestUsers.ClientForAsync(fixture.Factory, BmAdmin);
        var put = await admin.PutAsJsonAsync("/api/settings/alerts", new AlertSettingsRequest(2.00m, 1, 3, 2), TestUsers.Json);
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.False(await HasMissingAlertAsync(_seed.Mehmet));
    }

    [Fact]
    public async Task Removing_the_course_from_curriculum_reevaluates_alerts()
    {
        _seed = await SeedAsync(TermSeason.Fall, withCurriculum: true);
        await AddCurrentEnrollmentAsync(_seed.Newcomer, _seed.Math);
        await EvaluateAsync();
        Assert.True(await HasMissingAlertAsync(_seed.Mehmet));

        var admin = await TestUsers.ClientForAsync(fixture.Factory, BmAdmin);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/curriculum/courses/{_seed.CurriculumCourseIds["MAT101"]}")).StatusCode);

        Assert.False(await HasMissingAlertAsync(_seed.Mehmet));
    }

    [Fact]
    public async Task In_summer_missing_course_alerts_are_not_created_or_closed_but_the_list_is_still_shown()
    {
        _seed = await SeedAsync(TermSeason.Summer, withCurriculum: true);
        // Bahardan kalan açık eksik ders uyarısı
        await using (var db = fixture.CreateContext())
        {
            db.Alerts.Add(new Alert
            {
                StudentId = _seed.Mehmet.Id, Type = AlertType.MissingMandatoryCourses, TermId = _seed.PreviousTermId, CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }
        // Yaz okulunda MAT101 açıldı (bir öğrenci kayıtlı) ama Mehmet katılmıyor
        await AddCurrentEnrollmentAsync(_seed.Newcomer, _seed.Math);

        await EvaluateAsync();

        await using (var db = fixture.CreateContext())
        {
            var missing = await db.Alerts.Where(a => a.Type == AlertType.MissingMandatoryCourses).ToListAsync();
            var spring = Assert.Single(missing);                          // yaz için yeni uyarı açılmadı
            Assert.Null(spring.ResolvedAt);                               // bahardan kalan uyarı kapanmadı
            Assert.True(await db.Alerts.AnyAsync(a => a.Type == AlertType.LowGpa && a.StudentId == _seed.Mehmet.Id));   // diğer türler çalışıyor
        }

        var advisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        var progress = (await advisor.GetFromJsonAsync<CurriculumProgress>(ProgressUrl(_seed.Mehmet), TestUsers.Json))!;
        Assert.Contains(progress.Missing, m => m.Code == "MAT101");       // eksik ders listesi yazın da görünür
    }

    private async Task EvaluateAsync()
    {
        using var scope = fixture.Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IAlertEvaluator>().EvaluateAsync();
    }

    private async Task<bool> HasMissingAlertAsync(Student student)
    {
        await using var db = fixture.CreateContext();
        return await db.Alerts.AnyAsync(a => a.StudentId == student.Id && a.Type == AlertType.MissingMandatoryCourses && a.ResolvedAt == null);
    }

    private async Task AddCurrentEnrollmentAsync(Student student, Course course)
    {
        await using var db = fixture.CreateContext();
        db.StudentCourseEnrollments.Add(new StudentCourseEnrollment
        {
            StudentId = student.Id, CourseId = course.Id, TermId = _seed.CurrentTermId, Status = EnrollmentStatus.Enrolled, AttemptNumber = 1
        });
        await db.SaveChangesAsync();
    }

    private static Task<HttpResponseMessage> AddAsync(HttpClient client, int courseId, int semester, bool mandatory) =>
        client.PostAsJsonAsync("/api/curriculum/courses", new CurriculumCourseRequest(courseId, semester, mandatory), TestUsers.Json);

    private static string ProgressUrl(Student student) => $"/api/students/{student.Id}/curriculum-progress";

    private sealed record Seed(
        Student Mehmet, Student Newcomer, Course Math, Course Digital, int CurrentTermId, int PreviousTermId,
        Dictionary<string, int> CurriculumCourseIds);

    /// <summary>
    /// BM: Mehmet (3. sınıf, A1; MAT101'den kaldı, BM203'ü geçti, BM305'i bu dönem alıyor), yeni öğrenci (1. sınıf, A1).
    /// Müfredat (istenirse): MAT101 (1. yy), BM203 (3. yy), BM305 (5. yy) zorunlu; BMS21 seçmeli. Güncel dönem verilen türde.
    /// </summary>
    private async Task<Seed> SeedAsync(TermSeason currentSeason, bool withCurriculum = false, int graduationEcts = 240)
    {
        await using var db = fixture.CreateContext();
        var bm = new Department { Code = "BM", Name = "Bilgisayar Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var ee = new Department { Code = "EE", Name = "Elektrik-Elektronik Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var previous = new Term
        {
            AcademicYear = "2025-2026", Season = currentSeason == TermSeason.Summer ? TermSeason.Spring : TermSeason.Spring,
            StartDate = Today.AddDays(-200), EndDate = Today.AddDays(-40)
        };
        var current = new Term
        {
            AcademicYear = "2026-2027", Season = currentSeason, StartDate = Today.AddDays(-20), EndDate = Today.AddDays(60)
        };
        var math = new Course { Code = "MAT101", Name = "Matematik I", Credit = 4, Ects = 6 };
        var digital = new Course { Code = "BM203", Name = "Sayısal Tasarım", Credit = 4, Ects = 6 };
        var databases = new Course { Code = "BM305", Name = "Veritabanı Yönetim Sistemleri", Credit = 4, Ects = 6 };
        var mobile = new Course { Code = "BMS21", Name = "Mobil Programlama (seçmeli)", Credit = 3, Ects = 3 };
        var a1 = TestData.Advisor("A1", bm);
        var a2 = TestData.Advisor("A2", bm);
        var mehmet = TestData.Student(StudentUser, bm);
        mehmet.ClassYear = 3;
        mehmet.Gpa = 1.50m;
        var newcomer = TestData.Student(NewcomerUser, bm);
        newcomer.ClassYear = 1;

        db.AddRange(bm, ee, previous, current, math, digital, databases, mobile, a1, a2, mehmet, newcomer);
        db.AdvisorAssignments.AddRange(TestData.Assignment(mehmet, a1), TestData.Assignment(newcomer, a1));
        db.StudentCourseEnrollments.AddRange(
            new StudentCourseEnrollment { Student = mehmet, Course = math, Term = previous, Status = EnrollmentStatus.Failed, AttemptNumber = 1 },
            new StudentCourseEnrollment { Student = mehmet, Course = digital, Term = previous, Status = EnrollmentStatus.Passed, AttemptNumber = 1 },
            new StudentCourseEnrollment { Student = mehmet, Course = databases, Term = current, Status = EnrollmentStatus.Enrolled, AttemptNumber = 1 });

        var curriculumCourses = new Dictionary<string, CurriculumCourse>();
        if (withCurriculum)
        {
            var curriculum = new Curriculum { Department = bm, Name = "BM Lisans", GraduationEcts = graduationEcts, UpdatedAt = DateTime.UtcNow };
            foreach (var (course, semester, mandatory) in new[] { (math, 1, true), (digital, 3, true), (databases, 5, true), (mobile, 5, false) })
            {
                var cc = new CurriculumCourse { Course = course, Semester = semester, IsMandatory = mandatory };
                curriculum.Courses.Add(cc);
                curriculumCourses[course.Code] = cc;
            }
            db.Curricula.Add(curriculum);
        }
        await db.SaveChangesAsync();

        await TestUsers.CreateAsync(fixture.Factory, AdvisorA1, Roles.Advisor, advisorId: a1.Id);
        await TestUsers.CreateAsync(fixture.Factory, AdvisorA2, Roles.Advisor, advisorId: a2.Id);
        await TestUsers.CreateAsync(fixture.Factory, StudentUser, Roles.Student, studentId: mehmet.Id);
        await TestUsers.CreateAsync(fixture.Factory, NewcomerUser, Roles.Student, studentId: newcomer.Id);
        await TestUsers.CreateAsync(fixture.Factory, BmAdmin, Roles.DepartmentAdmin, departmentId: bm.Id);
        await TestUsers.CreateAsync(fixture.Factory, EeAdmin, Roles.DepartmentAdmin, departmentId: ee.Id);
        await TestUsers.CreateAsync(fixture.Factory, "sistem.admin", Roles.SystemAdmin);

        return new Seed(mehmet, newcomer, math, digital, current.Id, previous.Id, curriculumCourses.ToDictionary(x => x.Key, x => x.Value.Id));
    }
}
