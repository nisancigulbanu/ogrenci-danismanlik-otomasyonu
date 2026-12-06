using System.Net;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>
/// Görüşmeleri Excel'e aktarma (8.4): listedeki filtreli öğrencilerin ya da tek öğrencinin görüşmeleri; tarih aralığı;
/// not metinleri, önceki danışmanın notu ve paylaşılmamış not dahil; yetki ekrandaki zaman çizelgesiyle aynı; işlem kaydı.
/// </summary>
[Collection(DatabaseCollection.Name)]
public class MeetingNotesExportApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string ListUrl = "/api/students/meeting-notes/export";
    private static DateOnly Today => TestClock.Today;
    private int aliId, ayseId, eceId;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        await SeedAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Advisor_gets_notes_of_own_students_with_texts_and_a_summary()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "a1");

        using var workbook = await DownloadAsync(client, ListUrl);

        // Öğrenciler listedeki sırayla (ad), her öğrencinin görüşmeleri eskiden yeniye; Ayşe A2'nin öğrencisi
        var notes = Rows(workbook, "Görüşmeler");
        Assert.Equal(
            ["Ali|Eski danışman notu", "Ali|Kariyer görüşmesi", "Ali|=1+1", "Veli|Ders seçimi"],
            notes.Select(r => $"{r[1].Split(' ')[0]}|{r[7]}"));
        var career = notes[1];
        Assert.Equal(["220201001", "Ali Test", "3", "Telefon", "Kariyer", "Dr. Öğr. Üyesi Test A1", "Staja başvuracak", "CV hazırlayacak", "Evet", "Hayır"],
            new[] { career[0], career[1], career[2], career[4], career[5], career[6], career[8], career[9], career[10], career[11] });
        Assert.Equal("Dr. Öğr. Üyesi Test A0", notes[0][6]);                     // önceki danışmanın notu da girer
        var followUp = notes[2];
        Assert.Equal(["Hayır", "Evet", "GANO düşüşü", "Düşük GANO (2026 Güz)"], new[] { followUp[10], followUp[11], followUp[12], followUp[14] });
        Assert.False(workbook.Worksheet("Görüşmeler").Cell(4, 8).HasFormula);    // "=1+1" düz metin

        Assert.Equal(["Ali|3|Dikkat", "Can|0|Normal", "Veli|1|Normal"],
            Rows(workbook, "Öğrenci özeti").Select(r => $"{r[1].Split(' ')[0]}|{r[3]}|{r[5]}"));
    }

    [Fact]
    public async Task Date_range_includes_both_boundary_days()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "a1");

        using var workbook = await DownloadAsync(client, $"{ListUrl}?from={Today.AddDays(-40):yyyy-MM-dd}&to={Today.AddDays(-10):yyyy-MM-dd}");

        Assert.Equal(["Kariyer görüşmesi", "=1+1"], Rows(workbook, "Görüşmeler").Select(r => r[7]));
        Assert.Equal(["Ali|2", "Can|0", "Veli|0"], Rows(workbook, "Öğrenci özeti").Select(r => $"{r[1].Split(' ')[0]}|{r[3]}"));
    }

    [Theory]
    [InlineData("c=gpa:gt:3", new[] { "Ali" })]
    [InlineData("search=Veli", new[] { "Veli" })]
    [InlineData("c=gpa:lt:2", new[] { "Can" })]
    public async Task List_filters_choose_the_students(string filter, string[] students)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "a1");

        using var workbook = await DownloadAsync(client, $"{ListUrl}?{filter}");

        Assert.Equal(students, Rows(workbook, "Öğrenci özeti").Select(r => r[1].Split(' ')[0]));
        Assert.All(Rows(workbook, "Görüşmeler"), r => Assert.Contains(r[1].Split(' ')[0], students));
    }

    [Fact]
    public async Task Department_admin_gets_the_whole_department_but_not_others()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");

        using var workbook = await DownloadAsync(client, ListUrl);

        Assert.Equal(["Ali", "Ayşe", "Can", "Veli"], Rows(workbook, "Öğrenci özeti").Select(r => r[1].Split(' ')[0]));
        Assert.Equal(5, Rows(workbook, "Görüşmeler").Count);                    // Ece başka bölümde
    }

    [Fact]
    public async Task Single_student_export_has_only_that_student()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "a1");

        var response = await client.GetAsync($"/api/students/{aliId}/meeting-notes/export?from={Today.AddDays(-50):yyyy-MM-dd}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.StartsWith("gorusmeler-220201001-", response.Content.Headers.ContentDisposition!.FileNameStar ?? response.Content.Headers.ContentDisposition.FileName);
        using var workbook = new XLWorkbook(await response.Content.ReadAsStreamAsync());
        Assert.Equal(["Kariyer görüşmesi", "=1+1"], Rows(workbook, "Görüşmeler").Select(r => r[7]));
        Assert.Equal(["220201001"], Rows(workbook, "Öğrenci özeti").Select(r => r[0]));
    }

    [Fact]
    public async Task Single_student_export_follows_the_access_rules()
    {
        var advisor = await TestUsers.ClientForAsync(fixture.Factory, "a1");
        var admin = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");

        Assert.Equal(HttpStatusCode.Forbidden, (await advisor.GetAsync($"/api/students/{ayseId}/meeting-notes/export")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync($"/api/students/{eceId}/meeting-notes/export")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await advisor.GetAsync("/api/students/999999/meeting-notes/export")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/students/{ayseId}/meeting-notes/export")).StatusCode);
    }

    [Theory]
    [InlineData("ali")]
    [InlineData("sistem.admin")]
    public async Task Students_and_system_admin_cannot_export(string user)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, user);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(ListUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/students/{aliId}/meeting-notes/export")).StatusCode);
    }

    [Theory]
    [InlineData("from=2026-12-10&to=2026-12-01", "Başlangıç tarihi bitiş tarihinden sonra olamaz.")]
    [InlineData("c=foo:eq:1", "Bilinmeyen filtre alanı: 'foo'.")]
    public async Task Invalid_requests_return_400_with_a_message(string query, string message)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "a1");

        var response = await client.GetAsync($"{ListUrl}?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(message, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Export_is_audited_without_note_texts()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "a1");
        var from = Today.AddDays(-50);

        await DownloadAsync(client, $"{ListUrl}?c=gpa:gt:3&from={from:yyyy-MM-dd}");
        await DownloadAsync(client, $"/api/students/{aliId}/meeting-notes/export");

        await using var db = fixture.CreateContext();
        var logs = await db.AuditLogs.Where(l => l.Action == AuditActions.MeetingNotesExported).OrderBy(l => l.Id).ToListAsync();
        Assert.Equal(2, logs.Count);
        Assert.Null(logs[0].EntityId);
        Assert.Equal($"2 görüşme, 1 öğrenci; aralık: {from:yyyy-MM-dd}..; filtreler: kosullar=gpa:gt:3", logs[0].Details);
        Assert.Equal(aliId.ToString(), logs[1].EntityId);
        Assert.Equal("3 görüşme, 1 öğrenci; aralık: tümü; tek öğrenci", logs[1].Details);
        Assert.All(logs, l => Assert.DoesNotContain("Kariyer görüşmesi", l.Details));
    }

    private static async Task<XLWorkbook> DownloadAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl is { NoStore: true, Private: true });   // dosya tarayıcı önbelleğinde kalmaz
        return new XLWorkbook(await response.Content.ReadAsStreamAsync());
    }

    private static List<string[]> Rows(XLWorkbook workbook, string sheet)
    {
        var ws = workbook.Worksheet(sheet);
        var columns = ws.Row(1).CellsUsed().Count();
        return ws.RowsUsed().Skip(1).Select(r => Enumerable.Range(1, columns).Select(c => r.Cell(c).GetString()).ToArray()).ToList();
    }

    /// <summary>
    /// BM bölümü. A1'in öğrencileri: Ali (GANO 3,40; önceki danışmanı A0'ın 200 gün önceki notu, A1'in 40 gün önceki
    /// paylaşılmış kariyer görüşmesi ve 10 gün önceki takipli, paylaşılmamış, uyarı ele alınan notu), Can (GANO 1,90; not
    /// yok), Veli (GANO 2,90; 5 gün önce). A2: Ayşe (3 gün önce). Başka bölüm: Ece (3 gün önce).
    /// </summary>
    private async Task SeedAsync()
    {
        await using var db = fixture.CreateContext();
        var bm = new Department { Code = "BM", Name = "Bilgisayar Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var ee = new Department { Code = "EE", Name = "Elektrik Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var a0 = TestData.Advisor("A0", bm);
        var a1 = TestData.Advisor("A1", bm);
        var a2 = TestData.Advisor("A2", bm);
        var e1 = TestData.Advisor("E1", ee);
        Student Make(string number, string firstName, decimal gpa, Department department)
        {
            var s = TestData.Student(number, department);
            s.FirstName = firstName;
            s.LastName = "Test";
            s.Gpa = gpa;
            return s;
        }
        var ali = Make("220201001", "Ali", 3.40m, bm);
        ali.ClassYear = 3;
        var can = Make("220201003", "Can", 1.90m, bm);
        var veli = Make("220201004", "Veli", 2.90m, bm);
        var ayse = Make("220201002", "Ayşe", 3.60m, bm);
        var ece = Make("230201001", "Ece", 3.90m, ee);
        db.AddRange(a0, a1, a2, e1, ali, can, veli, ayse, ece);
        var former = TestData.Assignment(ali, a0);
        former.EndDate = new DateOnly(2025, 9, 1);
        db.AdvisorAssignments.AddRange(
            former, TestData.Assignment(ali, a1), TestData.Assignment(can, a1), TestData.Assignment(veli, a1),
            TestData.Assignment(ayse, a2), TestData.Assignment(ece, e1));
        await db.SaveChangesAsync();

        var followUpNote = Note(ali, a1, Today.AddDays(-10), "=1+1");
        followUpNote.RequiresFollowUp = true;
        followUpNote.FollowUpReason = "GANO düşüşü";
        var careerNote = Note(ali, a1, Today.AddDays(-40), "Kariyer görüşmesi");
        careerNote.MeetingType = MeetingType.Phone;
        careerNote.Topic = MeetingTopic.Career;
        careerNote.Decision = "Staja başvuracak";
        careerNote.NextStep = "CV hazırlayacak";
        careerNote.IsSharedWithStudent = true;
        db.MeetingNotes.AddRange(
            Note(ali, a0, Today.AddDays(-200), "Eski danışman notu"), careerNote, followUpNote,
            Note(veli, a1, Today.AddDays(-5), "Ders seçimi"),
            Note(ayse, a2, Today.AddDays(-3), "Ayşe ile görüşme"),
            Note(ece, e1, Today.AddDays(-3), "Ece ile görüşme"));
        await db.SaveChangesAsync();

        var term = new Term { AcademicYear = "2026-2027", Season = TermSeason.Fall, StartDate = Today.AddDays(-60), EndDate = Today.AddDays(60) };
        db.Alerts.Add(new Alert
        {
            StudentId = ali.Id, Type = AlertType.LowGpa, Term = term, CreatedAt = DateTime.UtcNow,
            DiscussedAt = DateTime.UtcNow, DiscussedInMeetingNoteId = followUpNote.Id
        });
        await db.SaveChangesAsync();
        (aliId, ayseId, eceId) = (ali.Id, ayse.Id, ece.Id);

        await TestUsers.CreateAsync(fixture.Factory, "a1", Roles.Advisor, advisorId: a1.Id);
        await TestUsers.CreateAsync(fixture.Factory, "ali", Roles.Student, studentId: ali.Id);
        await TestUsers.CreateAsync(fixture.Factory, "bolum.admin", Roles.DepartmentAdmin, departmentId: bm.Id);
        await TestUsers.CreateAsync(fixture.Factory, "sistem.admin", Roles.SystemAdmin);
    }

    private static MeetingNote Note(Student student, Advisor advisor, DateOnly date, string summary) => new()
    {
        StudentId = student.Id, AdvisorId = advisor.Id, AuthorTitle = advisor.Title, AuthorFullName = $"Test {advisor.StaffCode}",
        MeetingDate = date, MeetingType = MeetingType.InPerson, Topic = MeetingTopic.AcademicStatus, Summary = summary,
        CreatedAt = DateTime.UtcNow
    };
}
