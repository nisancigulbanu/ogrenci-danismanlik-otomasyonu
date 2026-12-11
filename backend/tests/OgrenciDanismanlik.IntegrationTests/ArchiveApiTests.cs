using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Archive;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>İsteğe bağlı dönem/yıl sonu ZIP arşivi, eski öğrenci not sınırı ve kategori arşivleme testleri.</summary>
[Collection(DatabaseCollection.Name)]
public class ArchiveApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string AdvisorA1 = "ayse.kaya";
    private const string AdvisorA2 = "veli.demir";
    private const string StudentMehmet = "220201034";
    private const string StudentElif = "230201012";
    private static readonly DateOnly Today = TestClock.Today;
    private static readonly byte[] PdfBytes = "%PDF-1.4\n% arsiv-test\n%%EOF"u8.ToArray();

    private Seed _seed = null!;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        _seed = await SeedAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Students_cannot_access_archive_endpoints()
    {
        var student = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);

        Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync("/api/archive/summary")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync("/api/archive/export")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await student.PostAsync("/api/archive/archive-closed-categories", null)).StatusCode);
    }

    [Fact]
    public async Task Advisor_downloads_zip_with_documents_and_only_own_notes_on_former_students()
    {
        var advisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        var summary = (await advisor.GetFromJsonAsync<ArchiveSummary>("/api/archive/summary", TestUsers.Json))!;
        Assert.Equal(1, summary.ActiveStudentCount);              // Mehmet
        Assert.Equal(1, summary.ClosedUnarchivedCategoryCount);
        var former = Assert.Single(summary.FormerStudents);       // Elif A2'ye geçti
        Assert.Equal(StudentElif, former.StudentNumber);
        Assert.Equal(1, former.OwnMeetingNoteCount);              // yalnızca A1'in yazdığı not sayılır

        var zipResp = await advisor.GetAsync("/api/archive/export?includeFormerStudents=true");
        Assert.Equal(HttpStatusCode.OK, zipResp.StatusCode);
        Assert.Equal("application/zip", zipResp.Content.Headers.ContentType?.MediaType);

        await using var zipStream = await zipResp.Content.ReadAsStreamAsync();
        using var zip = new ZipArchive(zipStream, ZipArchiveMode.Read);
        var names = zip.Entries.Select(e => e.FullName).ToList();

        Assert.Contains("ogrenciler.xlsx", names);
        Assert.Contains("gorusmeler.xlsx", names);
        Assert.Contains("eski-ogrenciler-kendi-notlarim.xlsx", names);
        Assert.Contains("arsiv-bilgi.txt", names);
        Assert.Contains(names, n => n.StartsWith("belgeler/Ders kayıt formu/220201034_", StringComparison.Ordinal) && n.EndsWith("_kayit.pdf"));

        using (var reader = new StreamReader(zip.GetEntry("arsiv-bilgi.txt")!.Open(), Encoding.UTF8))
        {
            var readme = await reader.ReadToEndAsync();
            Assert.Contains("6698 SAYILI KVKK UYARISI", readme);
        }

        await using (var formerStream = new MemoryStream())
        {
            await zip.GetEntry("eski-ogrenciler-kendi-notlarim.xlsx")!.Open().CopyToAsync(formerStream);
            formerStream.Position = 0;
            using var wb = new XLWorkbook(formerStream);
            var sheet = wb.Worksheet("Görüşmeler");
            var texts = sheet.RowsUsed().Skip(1).Select(r => r.Cell(8).GetString()).ToList();
            Assert.Contains("A1 kendi notu", texts);
            Assert.DoesNotContain("A2 gizli notu", texts);
        }

        // Audit kaydı düşer
        await using (var db = fixture.CreateContext())
        {
            Assert.True(await db.AuditLogs.AnyAsync(l => l.Action == AuditActions.ArchiveExported));
        }

        // Kapanmış kategori isteğe bağlı olarak listeden arşive kaldırılabilir (belge silinmez)
        var resetResp = await advisor.PostAsync("/api/archive/archive-closed-categories", null);
        Assert.Equal(HttpStatusCode.OK, resetResp.StatusCode);
        var reset = (await resetResp.Content.ReadFromJsonAsync<ArchiveCategoryResetResult>(TestUsers.Json))!;
        Assert.Equal(1, reset.ArchivedCount);

        await using (var db = fixture.CreateContext())
        {
            Assert.Equal(1, await db.Documents.CountAsync());
        }
    }

    private sealed record Seed(Student Mehmet, Student Elif, Advisor A1, Advisor A2);

    private async Task<Seed> SeedAsync()
    {
        await using var db = fixture.CreateContext();
        var bm = new Department { Code = "BM", Name = "Bilgisayar Mühendisliği", FacultyName = "Teknoloji Fakültesi" };
        var a1 = TestData.Advisor("A1", bm);
        var a2 = TestData.Advisor("A2", bm);
        var mehmet = TestData.Student(StudentMehmet, bm);
        var elif = TestData.Student(StudentElif, bm);
        var term = new Term { AcademicYear = "2026-2027", Season = TermSeason.Fall, StartDate = Today.AddDays(-60), EndDate = Today.AddDays(60) };
        db.AddRange(bm, a1, a2, mehmet, elif, term);
        db.AdvisorAssignments.AddRange(
            TestData.Assignment(mehmet, a1),
            new AdvisorAssignment { Student = elif, Advisor = a1, StartDate = Today.AddDays(-120), EndDate = Today.AddDays(-10), Source = AssignmentSource.Obis },
            TestData.Assignment(elif, a2));

        var category = new DocumentCategory
        {
            Advisor = a1, Name = "Ders kayıt formu", OpensOn = Today.AddDays(-30), ClosesOn = Today.AddDays(-5),
            ClosedAt = DateTime.UtcNow.AddDays(-5), CreatedAt = DateTime.UtcNow.AddDays(-30)
        };
        db.DocumentCategories.Add(category);

        // Aktif öğrenci Mehmet notu
        db.MeetingNotes.Add(new MeetingNote
        {
            Student = mehmet, Advisor = a1, AuthorTitle = a1.Title, AuthorFullName = $"{a1.FirstName} {a1.LastName}",
            MeetingDate = Today.AddDays(-5), MeetingType = MeetingType.InPerson, Topic = MeetingTopic.AcademicStatus,
            Summary = "Mehmet notu", CreatedAt = DateTime.UtcNow
        });

        // Eski öğrenci Elif: A1'in kendi notu + A2'nin (yeni danışman) notu
        db.MeetingNotes.AddRange(
            new MeetingNote
            {
                Student = elif, Advisor = a1, AuthorTitle = a1.Title, AuthorFullName = $"{a1.FirstName} {a1.LastName}",
                MeetingDate = Today.AddDays(-20), MeetingType = MeetingType.Online, Topic = MeetingTopic.Career,
                Summary = "A1 kendi notu", CreatedAt = DateTime.UtcNow
            },
            new MeetingNote
            {
                Student = elif, Advisor = a2, AuthorTitle = a2.Title, AuthorFullName = $"{a2.FirstName} {a2.LastName}",
                MeetingDate = Today.AddDays(-2), MeetingType = MeetingType.InPerson, Topic = MeetingTopic.CourseSelection,
                Summary = "A2 gizli notu", CreatedAt = DateTime.UtcNow
            });

        await db.SaveChangesAsync();

        await TestUsers.CreateAsync(fixture.Factory, AdvisorA1, Roles.Advisor, advisorId: a1.Id);
        await TestUsers.CreateAsync(fixture.Factory, AdvisorA2, Roles.Advisor, advisorId: a2.Id);
        await TestUsers.CreateAsync(fixture.Factory, StudentMehmet, Roles.Student, studentId: mehmet.Id);

        // Mehmet adına belge yükle (diskte gerçek dosya olsun)
        var studentClient = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);
        var openCat = new DocumentCategory
        {
            AdvisorId = a1.Id, Name = "Ders kayıt formu", OpensOn = Today.AddDays(-2), ClosesOn = Today.AddDays(5),
            CreatedAt = DateTime.UtcNow
        };
        openCat.Students.Add(new DocumentCategoryStudent { StudentId = mehmet.Id, AddedAt = DateTime.UtcNow });
        db.DocumentCategories.Add(openCat);
        await db.SaveChangesAsync();

        using var form = new MultipartFormDataContent();
        using var file = new ByteArrayContent(PdfBytes);
        file.Headers.ContentType = MediaTypeHeaderValue.Parse("application/pdf");
        form.Add(file, "file", "kayit.pdf");
        form.Add(new StringContent(openCat.Id.ToString()), "categoryId");
        var upload = await studentClient.PostAsync("/api/documents", form);
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);

        return new Seed(mehmet, elif, a1, a2);
    }
}
