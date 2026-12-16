using System.IO.Compression;
using System.Net;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>Görüşme tutanağı PDF'i ve toplu indirme (Salı revizyonu, madde 4): yetki ve dosya biçimi.</summary>
[Collection(DatabaseCollection.Name)]
public class MeetingMinutesApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string AdvisorA1 = "tutanak.a1";
    private const string AdvisorA2 = "tutanak.a2";
    private const string Head = "tutanak.baskan";
    private const string StudentUser = "tutanak.ogrenci";
    private static readonly DateOnly Today = TestClock.Today;

    private Seed _seed = null!;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        _seed = await SeedAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Active_advisor_downloads_one_note_as_pdf_and_it_is_logged()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        var response = await client.GetAsync($"/api/meeting-notes/{_seed.FirstNoteId}/minutes");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF"u8.ToArray(), bytes[..4]);
        Assert.Contains("gorusme-tutanagi-M-1-", response.Content.Headers.ContentDisposition?.FileName ?? "");
        await using var db = fixture.CreateContext();
        Assert.True(await db.AuditLogs.AnyAsync(l => l.Action == AuditActions.MeetingNotesExported && l.EntityId == _seed.StudentId.ToString()));
    }

    [Fact]
    public async Task All_minutes_come_as_one_pdf_or_as_a_zip_of_separate_pdfs()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, Head);

        var pdf = await client.GetAsync($"/api/students/{_seed.StudentId}/meeting-notes/minutes");
        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);

        var zipResponse = await client.GetAsync($"/api/students/{_seed.StudentId}/meeting-notes/minutes?format=zip");
        Assert.Equal(HttpStatusCode.OK, zipResponse.StatusCode);
        Assert.Equal("application/zip", zipResponse.Content.Headers.ContentType?.MediaType);
        await using var stream = await zipResponse.Content.ReadAsStreamAsync();
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        Assert.Equal(2, zip.Entries.Count);
        Assert.All(zip.Entries, e => Assert.EndsWith(".pdf", e.FullName));
    }

    [Fact]
    public async Task Other_advisor_and_student_cannot_download_minutes()
    {
        var other = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA2);
        var student = await TestUsers.ClientForAsync(fixture.Factory, StudentUser);

        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync($"/api/meeting-notes/{_seed.FirstNoteId}/minutes")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync($"/api/students/{_seed.StudentId}/meeting-notes/minutes")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync($"/api/meeting-notes/{_seed.FirstNoteId}/minutes")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await (await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1)).GetAsync("/api/meeting-notes/999999/minutes")).StatusCode);
    }

    private sealed record Seed(int StudentId, int FirstNoteId);

    private async Task<Seed> SeedAsync()
    {
        await using var db = fixture.CreateContext();
        var bm = new Department { Code = "BM", Name = "Bilgisayar Mühendisliği", FacultyName = "Teknoloji Fakültesi" };
        var a1 = TestData.Advisor("A1", bm);
        var a2 = TestData.Advisor("A2", bm);
        var mehmet = TestData.Student("M-1", bm);
        db.AddRange(bm, a1, a2, mehmet);
        db.AdvisorAssignments.Add(TestData.Assignment(mehmet, a1));

        MeetingNote Note(int daysAgo, string summary) => new()
        {
            Student = mehmet, Advisor = a1, AuthorTitle = a1.Title, AuthorFullName = $"{a1.FirstName} {a1.LastName}",
            MeetingDate = Today.AddDays(-daysAgo), MeetingType = MeetingType.InPerson, Topic = MeetingTopic.Other,
            TopicTitle = "Çift anadal", Summary = summary, Decision = "Başvuracak.", NextStep = "Belgeleri hazırlayacak.",
            RequiresFollowUp = true, FollowUpReason = "Başvuru sonucu", NextMeetingDate = Today.AddDays(7),
            CreatedAt = DateTime.UtcNow
        };
        var first = Note(30, "Çift anadal koşulları konuşuldu (ğüşiöç).");
        db.MeetingNotes.AddRange(first, Note(5, "Başvuru belgeleri kontrol edildi."));
        await db.SaveChangesAsync();
        bm.HeadAdvisorId = a2.Id;
        await db.SaveChangesAsync();

        await TestUsers.CreateAsync(fixture.Factory, AdvisorA1, Roles.Advisor, advisorId: a1.Id);
        await TestUsers.CreateAsync(fixture.Factory, AdvisorA2, Roles.Advisor, advisorId: a2.Id);
        await TestUsers.CreateAsync(fixture.Factory, Head, Roles.DepartmentAdmin, departmentId: bm.Id);
        await TestUsers.CreateAsync(fixture.Factory, StudentUser, Roles.Student, studentId: mehmet.Id);
        return new Seed(mehmet.Id, first.Id);
    }
}
