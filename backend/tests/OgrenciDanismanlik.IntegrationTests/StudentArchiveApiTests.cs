using System.Net;
using System.Net.Http.Json;
using OgrenciDanismanlik.Application.Archive;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>
/// Arşiv sekmesi (Salı revizyonu, madde 2): mezun / kaydı silinmiş öğrenciler ana listeden çıkar, Arşiv'de salt okunur
/// görünür. Danışman yalnızca kendi eski öğrencilerini ve onlardaki kendi notlarını, bölüm başkanı bölümün tümünü görür.
/// </summary>
[Collection(DatabaseCollection.Name)]
public class StudentArchiveApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string AdvisorA1 = "arsiv.a1";
    private const string AdvisorA2 = "arsiv.a2";
    private const string Head = "arsiv.baskan";
    private const string OtherHead = "arsiv.baska.baskan";
    private const string StudentUser = "arsiv.ogrenci";
    private static readonly DateOnly Today = TestClock.Today;

    private Seed _seed = null!;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        _seed = await SeedAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Advisor_sees_only_own_former_students_in_archive()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        var page = (await client.GetFromJsonAsync<PagedResult<ArchivedStudentItem>>("/api/archive/students", TestUsers.Json))!;

        // Elif (mezun, A1'in eski öğrencisi). Can kaydı silindi ama A2'nin öğrencisiydi; Ali danışman değiştirdi, hâlâ kayıtlı.
        var elif = Assert.Single(page.Items);
        Assert.Equal("E-1", elif.StudentNumber);
        Assert.Equal(StudentStatus.Graduated, elif.Status);
        Assert.Equal(Today.AddDays(-10), elif.LeftOn);
    }

    [Fact]
    public async Task Advisor_reads_former_student_record_with_only_own_notes()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        var detail = (await client.GetFromJsonAsync<ArchivedStudentDetail>($"/api/archive/students/{_seed.Elif.Id}", TestUsers.Json))!;

        Assert.True(detail.OwnNotesOnly);
        Assert.Equal(["A1 notu"], detail.MeetingNotes.Select(n => n.Summary));
        Assert.Equal(2, detail.Assignments.Count);
        Assert.Equal("Bilgisayar Mühendisliği", detail.DepartmentName);
    }

    [Fact]
    public async Task Advisor_cannot_read_archive_record_of_someone_elses_student_or_an_enrolled_student()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/archive/students/{_seed.Can.Id}")).StatusCode);
        // Ali'nin kaydı sürüyor (yalnızca danışmanı değişti): arşivde değil
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/archive/students/{_seed.Ali.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/archive/students/999999")).StatusCode);
    }

    [Fact]
    public async Task Archive_is_read_only_for_the_former_advisor()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        var response = await client.PostAsJsonAsync($"/api/students/{_seed.Elif.Id}/meeting-notes", new { summary = "Yeni not" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Former_advisor_sees_only_documents_uploaded_until_the_end_of_own_term()
    {
        // Elif: önce A2 (400–200 gün önce), sonra A1 (200–10 gün önce, son danışman)
        var duringA2 = await AddDocumentAsync(_seed.Elif, "a2-donemi.pdf", daysAgo: 300);
        var duringA1 = await AddDocumentAsync(_seed.Elif, "a1-donemi.pdf", daysAgo: 50);

        var former = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA2);
        var formerView = (await former.GetFromJsonAsync<ArchivedStudentDetail>($"/api/archive/students/{_seed.Elif.Id}", TestUsers.Json))!;
        Assert.Equal(["a2-donemi.pdf"], formerView.Documents.Select(d => d.OriginalFileName));
        Assert.Equal(HttpStatusCode.OK,
            (await former.GetAsync($"/api/archive/students/{_seed.Elif.Id}/documents/{duringA2}/file")).StatusCode);
        // Kendi döneminden sonra yüklenen belge adresi bilinse de indirilemez
        Assert.Equal(HttpStatusCode.NotFound,
            (await former.GetAsync($"/api/archive/students/{_seed.Elif.Id}/documents/{duringA1}/file")).StatusCode);

        var last = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        var lastView = (await last.GetFromJsonAsync<ArchivedStudentDetail>($"/api/archive/students/{_seed.Elif.Id}", TestUsers.Json))!;
        Assert.Equal(["a1-donemi.pdf", "a2-donemi.pdf"], lastView.Documents.Select(d => d.OriginalFileName));
        Assert.Equal(HttpStatusCode.OK,
            (await last.GetAsync($"/api/archive/students/{_seed.Elif.Id}/documents/{duringA2}/file")).StatusCode);

        var head = await TestUsers.ClientForAsync(fixture.Factory, Head);
        var headView = (await head.GetFromJsonAsync<ArchivedStudentDetail>($"/api/archive/students/{_seed.Elif.Id}", TestUsers.Json))!;
        Assert.Equal(2, headView.Documents.Count);
    }

    [Fact]
    public async Task Department_head_sees_whole_department_archive_with_all_notes()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, Head);

        var page = (await client.GetFromJsonAsync<PagedResult<ArchivedStudentItem>>("/api/archive/students", TestUsers.Json))!;
        Assert.Equal(["C-1", "E-1", "R-1"], page.Items.Select(s => s.StudentNumber));
        Assert.True(page.Items.Single(s => s.StudentNumber == "R-1").RemovedFromObis);

        var detail = (await client.GetFromJsonAsync<ArchivedStudentDetail>($"/api/archive/students/{_seed.Elif.Id}", TestUsers.Json))!;
        Assert.False(detail.OwnNotesOnly);
        Assert.Equal(2, detail.MeetingNotes.Count);

        var withdrawn = (await client.GetFromJsonAsync<PagedResult<ArchivedStudentItem>>("/api/archive/students?status=Withdrawn", TestUsers.Json))!;
        Assert.Equal(["C-1"], withdrawn.Items.Select(s => s.StudentNumber));
    }

    [Fact]
    public async Task Department_head_of_another_department_cannot_read_the_archive_record()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, OtherHead);

        var page = (await client.GetFromJsonAsync<PagedResult<ArchivedStudentItem>>("/api/archive/students", TestUsers.Json))!;
        Assert.Equal(["O-1"], page.Items.Select(s => s.StudentNumber));   // yalnızca kendi bölümünün mezunu
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/archive/students/{_seed.Elif.Id}")).StatusCode);
    }

    [Fact]
    public async Task Main_student_list_shows_only_enrolled_students()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, Head);

        var page = (await client.GetFromJsonAsync<PagedResult<StudentListItem>>("/api/students", TestUsers.Json))!;

        Assert.Equal(["A-1", "M-1"], page.Items.Select(s => s.StudentNumber).Order());
    }

    [Fact]
    public async Task Students_cannot_use_the_archive()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, StudentUser);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/archive/students")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/archive/students/{_seed.Elif.Id}")).StatusCode);
    }

    /// <summary>Belgeyi doğrudan ekler: dosya test klasörüne, kayıt veritabanına; yüklenme zamanı geçmişte.</summary>
    private async Task<int> AddDocumentAsync(Student student, string fileName, int daysAgo)
    {
        byte[] content = "%PDF-1.4 arsiv"u8.ToArray();
        var stored = Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(fixture.Factory.DocumentStoragePath);
        await File.WriteAllBytesAsync(Path.Combine(fixture.Factory.DocumentStoragePath, stored), content);

        await using var db = fixture.CreateContext();
        var document = new Document
        {
            StudentId = student.Id, Type = DocumentType.Petition, OriginalFileName = fileName, StoredFileName = stored,
            ContentType = "application/pdf", SizeBytes = content.Length, Status = DocumentStatus.Reviewed,
            ReviewedAt = DateTime.UtcNow.AddDays(-daysAgo), UploadedAt = DateTime.UtcNow.AddDays(-daysAgo)
        };
        db.Documents.Add(document);
        await db.SaveChangesAsync();
        return document.Id;
    }

    private sealed record Seed(Student Elif, Student Can, Student Ali);

    private async Task<Seed> SeedAsync()
    {
        await using var db = fixture.CreateContext();
        var bm = new Department { Code = "BM", Name = "Bilgisayar Mühendisliği", FacultyName = "Teknoloji Fakültesi" };
        var em = new Department { Code = "EM", Name = "Elektrik Mühendisliği", FacultyName = "Teknoloji Fakültesi" };
        var a1 = TestData.Advisor("A1", bm);
        var a2 = TestData.Advisor("A2", bm);
        var mehmet = TestData.Student("M-1", bm);
        var elif = TestData.Student("E-1", bm);
        elif.Status = StudentStatus.Graduated;
        var can = TestData.Student("C-1", bm);
        can.Status = StudentStatus.Withdrawn;
        var ali = TestData.Student("A-1", bm);
        var removed = TestData.Student("R-1", bm);
        removed.IsActive = false;                       // OBİS listesinden kalkmış
        var otherDepartment = TestData.Student("O-1", em);
        otherDepartment.Status = StudentStatus.Graduated;
        db.AddRange(bm, em, a1, a2, mehmet, elif, can, ali, removed, otherDepartment);

        AdvisorAssignment Ended(Student s, Advisor a, int startDaysAgo, int endDaysAgo) => new()
        {
            Student = s, Advisor = a, StartDate = Today.AddDays(-startDaysAgo), EndDate = Today.AddDays(-endDaysAgo),
            Source = AssignmentSource.Obis
        };
        db.AdvisorAssignments.AddRange(
            TestData.Assignment(mehmet, a1),
            Ended(elif, a2, 400, 200),
            Ended(elif, a1, 200, 10),
            Ended(can, a2, 300, 5),
            Ended(ali, a1, 300, 30),
            TestData.Assignment(ali, a2),
            Ended(removed, a2, 300, 3));

        MeetingNote Note(Student s, Advisor a, string summary) => new()
        {
            Student = s, Advisor = a, AuthorTitle = a.Title, AuthorFullName = $"{a.FirstName} {a.LastName}",
            MeetingDate = Today.AddDays(-50), MeetingType = MeetingType.InPerson, Topic = MeetingTopic.AcademicStatus,
            Summary = summary, CreatedAt = DateTime.UtcNow
        };
        db.MeetingNotes.AddRange(Note(elif, a1, "A1 notu"), Note(elif, a2, "A2 notu"));
        await db.SaveChangesAsync();

        bm.HeadAdvisorId = a2.Id;
        await db.SaveChangesAsync();

        await TestUsers.CreateAsync(fixture.Factory, AdvisorA1, Roles.Advisor, advisorId: a1.Id);
        await TestUsers.CreateAsync(fixture.Factory, AdvisorA2, Roles.Advisor, advisorId: a2.Id);
        await TestUsers.CreateAsync(fixture.Factory, Head, Roles.DepartmentAdmin, departmentId: bm.Id);
        await TestUsers.CreateAsync(fixture.Factory, OtherHead, Roles.DepartmentAdmin, departmentId: em.Id);
        await TestUsers.CreateAsync(fixture.Factory, StudentUser, Roles.Student, studentId: elif.Id);
        return new Seed(elif, can, ali);
    }
}
