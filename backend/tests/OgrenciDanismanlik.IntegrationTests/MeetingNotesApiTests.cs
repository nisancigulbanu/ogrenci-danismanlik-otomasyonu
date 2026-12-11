using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.AdvisorAssignments;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.MeetingNotes;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Auditing;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>Görüşme notları API'si ve yetki kuralları (rapor F6, Senaryo 2).</summary>
[Collection(DatabaseCollection.Name)]
public class MeetingNotesApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string AdvisorA1 = "ayse.kaya";
    private const string AdvisorA2 = "veli.demir";
    private const string StudentUser = "220201034";
    private const string SecretText = "GİZLİ-ÖZET-METNİ";
    private const string FollowUpReasonText = "GİZLİ-TAKİP-NEDENİ";

    private static readonly DateOnly Today = TestClock.Today;
    private Seed _seed = null!;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        _seed = await SeedAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Advisor_creates_note_and_gets_201_with_permissions()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        var response = await client.PostAsJsonAsync(NotesUrl(_seed.Mehmet), Request() with
        {
            Decision = "  Çalışma planı hazırlanacak  ", NextStep = "   ", RequiresFollowUp = true, NextMeetingDate = Today.AddDays(7),
            FollowUpReason = "  GANO düşüşü izlenecek  "
        }, TestUsers.Json);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var note = (await response.Content.ReadFromJsonAsync<MeetingNoteItem>(TestUsers.Json))!;
        Assert.Equal($"/api/meeting-notes/{note.Id}", response.Headers.Location!.OriginalString);
        Assert.Equal("Çalışma planı hazırlanacak", note.Decision);     // kırpıldı
        Assert.Null(note.NextStep);                                     // boşluk → null
        Assert.Equal(Today.AddDays(7), note.NextMeetingDate);
        Assert.Equal("GANO düşüşü izlenecek", note.FollowUpReason);    // kırpıldı
        Assert.Equal("Dr. Öğr. Üyesi Test A1", note.AdvisorName);
        Assert.False(note.IsByFormerAdvisor);
        Assert.True(note.CanEdit);
        Assert.True(note.CanDelete);
        Assert.Equal(DateTimeKind.Utc, note.CreatedAt.Kind);
    }

    [Fact]
    public async Task Other_topic_requires_title_and_clears_it_for_other_topics()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        var missing = await client.PostAsJsonAsync(NotesUrl(_seed.Mehmet), Request() with { Topic = MeetingTopic.Other, TopicTitle = "   " }, TestUsers.Json);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);

        var created = await CreateAsync(client, Request() with { Topic = MeetingTopic.Other, TopicTitle = "  Çift anadal başvurusu  " });
        Assert.Equal("Çift anadal başvurusu", created.TopicTitle);

        var updated = await client.PutAsJsonAsync($"/api/meeting-notes/{created.Id}",
            Request() with { Topic = MeetingTopic.Career, TopicTitle = "önemsiz" }, TestUsers.Json);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var updatedNote = (await updated.Content.ReadFromJsonAsync<MeetingNoteItem>(TestUsers.Json))!;
        Assert.Null(updatedNote.TopicTitle);
    }

    [Fact]
    public async Task Created_note_is_audited_without_its_text()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        var note = await CreateAsync(client, Request() with { Decision = SecretText });

        await using var db = fixture.CreateContext();
        var log = await db.AuditLogs.SingleAsync(l => l.EntityType == nameof(MeetingNote) && l.Action == AuditActions.Created);
        Assert.Equal(note.Id.ToString(), log.EntityId);
        Assert.Equal(_seed.A1UserId, log.UserId);
        Assert.Contains($"\"StudentId\":{_seed.Mehmet.Id}", log.Details);
        Assert.Contains($"\"Summary\":\"{AuditSaveChangesInterceptor.MaskedValue}\"", log.Details);
        Assert.Contains("\"NextStep\":null", log.Details);              // boş alan "(gizli)" yazılmaz
        Assert.Contains("\"MeetingType\":\"InPerson\"", log.Details);   // enum'lar metin olarak
        Assert.False(await db.AuditLogs.AnyAsync(l => l.Details!.Contains(SecretText)));
    }

    [Fact]
    public async Task Advisor_sees_all_notes_newest_first()
    {
        await AddNoteAsync(_seed.Mehmet, _seed.A1, Today.AddDays(-30), shared: true);
        await AddNoteAsync(_seed.Mehmet, _seed.A1, Today.AddDays(-2), shared: false, followUp: Today.AddDays(5));
        await AddNoteAsync(_seed.Mehmet, _seed.A1, Today.AddDays(-10), shared: true);
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        var list = await GetListAsync(client, NotesUrl(_seed.Mehmet));

        Assert.True(list.CanCreate);
        Assert.Equal(3, list.TotalCount);
        Assert.Equal([Today.AddDays(-2), Today.AddDays(-10), Today.AddDays(-30)], list.Items.Select(n => n.MeetingDate));
        Assert.True(list.Items[0].RequiresFollowUp);
        Assert.Equal(Today.AddDays(5), list.Items[0].NextMeetingDate);

        await using var db = fixture.CreateContext();
        Assert.True(await db.AuditLogs.AnyAsync(l =>
            l.Action == AuditActions.StudentViewed && l.Details == "Görüşme notları" && l.EntityId == _seed.Mehmet.Id.ToString()));
    }

    [Fact]
    public async Task Paging_returns_requested_page()
    {
        for (var i = 1; i <= 3; i++)
        {
            await AddNoteAsync(_seed.Mehmet, _seed.A1, Today.AddDays(-i));
        }
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        var page = await GetListAsync(client, NotesUrl(_seed.Mehmet) + "?page=2&pageSize=2");

        Assert.Equal(3, page.TotalCount);
        Assert.Equal([Today.AddDays(-3)], page.Items.Select(n => n.MeetingDate));
    }

    [Fact]
    public async Task Student_sees_only_own_shared_notes_without_advisor_internal_fields()
    {
        // Takip işaretli, uyarıya bağlı ve paylaşılmış not: öğrenciye takip/uyarı bilgisi hiç gitmemeli
        var sharedId = await AddNoteAsync(_seed.Mehmet, _seed.A1, Today.AddDays(-3), shared: true, followUp: Today.AddDays(5));
        await LinkAlertAsync(_seed.Mehmet, sharedId);
        await AddNoteAsync(_seed.Mehmet, _seed.A1, Today.AddDays(-1), shared: false);
        await AddNoteAsync(_seed.Zeynep, _seed.A2, Today.AddDays(-2), shared: true);     // başka öğrencinin notu
        var client = await TestUsers.ClientForAsync(fixture.Factory, StudentUser);

        var response = await client.GetAsync(SharedNotesUrl);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(FollowUpReasonText, json);                     // 8.1: takip nedeni öğrenciye gitmez
        foreach (var hidden in new[] { "requiresFollowUp", "followUpReason", "nextMeetingDate", "discussedAlertIds", "isSharedWithStudent", "canEdit", "canDelete", "canCreate" })
        {
            Assert.DoesNotContain($"\"{hidden}\"", json);                   // alan yapısal olarak yok (boş değer de dönmez)
        }
        var list = JsonSerializer.Deserialize<SharedNoteList>(json, TestUsers.Json)!;
        var note = Assert.Single(list.Items);
        Assert.Equal(sharedId, note.Id);
        Assert.Equal(1, list.TotalCount);
        Assert.Equal("Dr. Öğr. Üyesi Test A1", note.AdvisorName);
    }

    [Fact]
    public async Task Student_shared_notes_include_former_advisor_notes_and_page()
    {
        await AddNoteAsync(_seed.Mehmet, _seed.A1, Today.AddDays(-10), shared: true);
        await ReassignAsync(_seed.Mehmet, _seed.A2);
        await AddNoteAsync(_seed.Mehmet, _seed.A2, Today.AddDays(-2), shared: true);
        await AddNoteAsync(_seed.Mehmet, _seed.A2, Today.AddDays(-1), shared: true);
        var client = await TestUsers.ClientForAsync(fixture.Factory, StudentUser);

        var first = await GetSharedAsync(client, SharedNotesUrl + "?page=1&pageSize=2");
        var second = await GetSharedAsync(client, SharedNotesUrl + "?page=2&pageSize=2");

        Assert.Equal(3, first.TotalCount);
        Assert.Equal([Today.AddDays(-1), Today.AddDays(-2)], first.Items.Select(n => n.MeetingDate));
        var former = Assert.Single(second.Items);
        Assert.Equal("Dr. Öğr. Üyesi Test A1", former.AdvisorName);   // eski danışmanın paylaşılan notu da görünür
    }

    [Fact]
    public async Task Student_shared_notes_view_is_audited()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, StudentUser);

        await GetSharedAsync(client, SharedNotesUrl);

        await using var db = fixture.CreateContext();
        var log = await db.AuditLogs.SingleAsync(l => l.Action == AuditActions.StudentViewed);
        Assert.Equal(_seed.Mehmet.Id.ToString(), log.EntityId);
    }

    [Theory]
    [InlineData(AdvisorA1)]
    [InlineData("bolum.admin")]
    [InlineData("sistem.admin")]
    public async Task Only_students_can_use_shared_notes_endpoint(string userName)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, userName);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(SharedNotesUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await fixture.Factory.CreateClient().GetAsync(SharedNotesUrl)).StatusCode);
    }

    [Fact]
    public async Task Student_cannot_use_advisor_note_list_or_write_notes()
    {
        var noteId = await AddNoteAsync(_seed.Mehmet, _seed.A1, Today, shared: true);
        var client = await TestUsers.ClientForAsync(fixture.Factory, StudentUser);

        // Tam liste (takip ve uyarı alanlarıyla) yalnızca danışmana; öğrenci kendi kaydı için bile alamaz
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(NotesUrl(_seed.Mehmet))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(NotesUrl(_seed.Mehmet), Request(), TestUsers.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"/api/meeting-notes/{noteId}", Request(), TestUsers.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync($"/api/meeting-notes/{noteId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(NotesUrl(_seed.Zeynep))).StatusCode);
    }

    [Fact]
    public async Task Other_advisor_cannot_read_write_or_change_notes_and_denial_is_audited()
    {
        var noteId = await AddNoteAsync(_seed.Mehmet, _seed.A1, Today);
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA2);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(NotesUrl(_seed.Mehmet))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(NotesUrl(_seed.Mehmet), Request(), TestUsers.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"/api/meeting-notes/{noteId}", Request(), TestUsers.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync($"/api/meeting-notes/{noteId}")).StatusCode);

        await using var db = fixture.CreateContext();
        Assert.True(await db.AuditLogs.AnyAsync(l => l.Action == AuditActions.StudentAccessDenied && l.UserId == _seed.A2UserId));
        Assert.Equal(1, await db.MeetingNotes.CountAsync());
    }

    [Fact]
    public async Task System_admin_cannot_access_meeting_notes()
    {
        var noteId = await AddNoteAsync(_seed.Mehmet, _seed.A1, Today, shared: true);
        var client = await TestUsers.ClientForAsync(fixture.Factory, "sistem.admin");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(NotesUrl(_seed.Mehmet))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(NotesUrl(_seed.Mehmet), Request(), TestUsers.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"/api/meeting-notes/{noteId}", Request(), TestUsers.Json)).StatusCode);
    }

    [Fact]
    public async Task Department_admin_reads_all_notes_of_department_but_cannot_write()
    {
        // Mehmet'in notu (A1, paylaşılmamış dahil) ve Zeynep'in notu (A2): bölüm başkanı ikisini de görür
        var noteId = await AddNoteAsync(_seed.Mehmet, _seed.A1, Today, shared: false);
        await AddNoteAsync(_seed.Zeynep, _seed.A2, Today.AddDays(-2));
        var client = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");

        var mehmetNotes = await GetListAsync(client, NotesUrl(_seed.Mehmet));
        var item = Assert.Single(mehmetNotes.Items);
        Assert.False(mehmetNotes.CanCreate);
        Assert.False(item.CanEdit);
        Assert.False(item.CanDelete);
        Assert.Equal("Dr. Öğr. Üyesi Test A1", item.AdvisorName);
        Assert.Single((await GetListAsync(client, NotesUrl(_seed.Zeynep))).Items);

        // 8.1: bölüm başkanı takip nedenini de görür (salt okunur)
        await AddNoteAsync(_seed.Mehmet, _seed.A1, Today.AddDays(-1), followUp: Today.AddDays(3));
        Assert.Contains(FollowUpReasonText, (await GetListAsync(client, NotesUrl(_seed.Mehmet))).Items.Select(n => n.FollowUpReason));

        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(NotesUrl(_seed.Mehmet), Request(), TestUsers.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"/api/meeting-notes/{noteId}", Request(), TestUsers.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync($"/api/meeting-notes/{noteId}")).StatusCode);
    }

    [Fact]
    public async Task Department_admin_of_other_department_cannot_read_notes()
    {
        await AddNoteAsync(_seed.Mehmet, _seed.A1, Today);
        await using (var db = fixture.CreateContext())
        {
            var ee = new Department { Code = "EE", Name = "Elektrik-Elektronik Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
            db.Departments.Add(ee);
            await db.SaveChangesAsync();
            await TestUsers.CreateAsync(fixture.Factory, "ee.admin", Roles.DepartmentAdmin, departmentId: ee.Id);
        }
        var client = await TestUsers.ClientForAsync(fixture.Factory, "ee.admin");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(NotesUrl(_seed.Mehmet))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/students/{_seed.Mehmet.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/students/{_seed.Mehmet.Id}/advisor-assignments")).StatusCode);
    }

    [Fact]
    public async Task Advisor_cannot_open_any_data_of_other_advisors_student_by_changing_the_id()
    {
        // Zeynep A2'nin öğrencisi; A1 adres çubuğundaki id'yi Zeynep'inkiyle değiştirir
        await AddNoteAsync(_seed.Zeynep, _seed.A2, Today);
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        var id = _seed.Zeynep.Id;

        string[] urls =
        [
            $"/api/students/{id}",
            $"/api/students/{id}/meeting-notes",
            $"/api/students/{id}/advisor-assignments",
            $"/api/students/{id}/alerts",
            $"/api/appointments?studentId={id}",
            $"/api/documents?studentId={id}"
        ];
        foreach (var url in urls)
        {
            var status = (await client.GetAsync(url)).StatusCode;
            Assert.True(status is HttpStatusCode.Forbidden or HttpStatusCode.NotFound, $"{url} → {(int)status}");
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(NotesUrl(_seed.Zeynep), Request(), TestUsers.Json)).StatusCode);
    }

    [Fact]
    public async Task Note_keeps_author_title_and_name_even_if_advisor_changes_or_leaves()
    {
        var a1Client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        var created = await CreateAsync(a1Client, Request());
        Assert.Equal("Dr. Öğr. Üyesi Test A1", created.AdvisorName);

        await using (var db = fixture.CreateContext())
        {
            var stored = await db.MeetingNotes.SingleAsync(n => n.Id == created.Id);
            Assert.Equal(("Dr. Öğr. Üyesi", "Test A1"), (stored.AuthorTitle, stored.AuthorFullName));

            // Danışmanın unvanı değişir ve OBİS'ten artık gelmez (sistemden ayrılır)
            var advisor = await db.Advisors.SingleAsync(a => a.Id == _seed.A1.Id);
            (advisor.Title, advisor.LastName, advisor.IsActive) = ("Doç. Dr.", "Değişti", false);
            await db.SaveChangesAsync();
        }

        await ReassignAsync(_seed.Mehmet, to: _seed.A2);
        var a2Client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA2);
        var seen = Assert.Single((await GetListAsync(a2Client, NotesUrl(_seed.Mehmet))).Items);
        Assert.Equal("Dr. Öğr. Üyesi Test A1", seen.AdvisorName);
        Assert.True(seen.IsByFormerAdvisor);
    }

    [Fact]
    public async Task After_reassignment_new_advisor_sees_history_but_only_author_rules_apply()
    {
        var a1Client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        var note = await CreateAsync(a1Client, Request());
        await ReassignAsync(_seed.Mehmet, to: _seed.A2);
        var a2Client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA2);

        // Yeni danışman geçmişi görür ama eski danışmanın notunu değiştiremez
        var list = await GetListAsync(a2Client, NotesUrl(_seed.Mehmet));
        var seen = Assert.Single(list.Items);
        Assert.True(seen.IsByFormerAdvisor);
        Assert.False(seen.CanEdit);
        Assert.False(seen.CanDelete);
        Assert.True(list.CanCreate);
        Assert.Equal(HttpStatusCode.Forbidden, (await a2Client.PutAsJsonAsync($"/api/meeting-notes/{note.Id}", Request(), TestUsers.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await a2Client.DeleteAsync($"/api/meeting-notes/{note.Id}")).StatusCode);

        // Eski danışman öğrenciye erişimini kaybeder; kendi notunu da değiştiremez
        Assert.Equal(HttpStatusCode.Forbidden, (await a1Client.GetAsync(NotesUrl(_seed.Mehmet))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await a1Client.PutAsJsonAsync($"/api/meeting-notes/{note.Id}", Request(), TestUsers.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await a1Client.DeleteAsync($"/api/meeting-notes/{note.Id}")).StatusCode);

        // Yeni danışman kendi notunu ekleyebilir
        Assert.Equal(HttpStatusCode.Created, (await a2Client.PostAsJsonAsync(NotesUrl(_seed.Mehmet), Request(), TestUsers.Json)).StatusCode);
    }

    [Fact]
    public async Task Follow_up_reason_is_audited_masked_and_removed_with_the_follow_up()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        var note = await CreateAsync(client, Request() with { RequiresFollowUp = true, FollowUpReason = FollowUpReasonText });
        Assert.Equal(FollowUpReasonText, note.FollowUpReason);

        // Takip işareti kalkınca neden de silinir (veritabanı kuralı da bunu ister)
        var response = await client.PutAsJsonAsync($"/api/meeting-notes/{note.Id}",
            Request() with { RequiresFollowUp = false, FollowUpReason = FollowUpReasonText }, TestUsers.Json);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null((await response.Content.ReadFromJsonAsync<MeetingNoteItem>(TestUsers.Json))!.FollowUpReason);

        await using var db = fixture.CreateContext();
        Assert.Null((await db.MeetingNotes.SingleAsync(n => n.Id == note.Id)).FollowUpReason);
        Assert.False(await db.AuditLogs.AnyAsync(l => l.Details!.Contains(FollowUpReasonText)));
    }

    [Fact]
    public async Task Author_updates_note_and_change_is_audited_without_text()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        var note = await CreateAsync(client, Request());

        var response = await client.PutAsJsonAsync($"/api/meeting-notes/{note.Id}",
            Request() with { Summary = SecretText, IsSharedWithStudent = true, Topic = MeetingTopic.Career }, TestUsers.Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = (await response.Content.ReadFromJsonAsync<MeetingNoteItem>(TestUsers.Json))!;
        Assert.Equal(SecretText, updated.Summary);
        Assert.Equal(MeetingTopic.Career, updated.Topic);
        Assert.NotNull(updated.UpdatedAt);

        await using var db = fixture.CreateContext();
        var log = await db.AuditLogs.SingleAsync(l => l.EntityType == nameof(MeetingNote) && l.Action == AuditActions.Updated);
        Assert.Contains("\"Summary\":{\"Changed\":true}", log.Details);
        Assert.Contains("\"IsSharedWithStudent\":{\"Old\":false,\"New\":true}", log.Details);
        Assert.DoesNotContain("MeetingDate", log.Details);               // değişmeyen alan yazılmaz
        Assert.False(await db.AuditLogs.AnyAsync(l => l.Details!.Contains(SecretText)));
    }

    [Fact]
    public async Task Author_deletes_within_24_hours_and_deletion_is_audited_with_ids_only()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        var note = await CreateAsync(client, Request() with { Summary = SecretText });

        var response = await client.DeleteAsync($"/api/meeting-notes/{note.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await using var db = fixture.CreateContext();
        Assert.False(await db.MeetingNotes.AnyAsync());
        var log = await db.AuditLogs.SingleAsync(l => l.EntityType == nameof(MeetingNote) && l.Action == AuditActions.Deleted);
        Assert.Equal(note.Id.ToString(), log.EntityId);
        Assert.Equal(_seed.A1UserId, log.UserId);
        Assert.Equal($"{{\"AdvisorId\":{_seed.A1.Id},\"StudentId\":{_seed.Mehmet.Id}}}", log.Details);
        Assert.False(await db.AuditLogs.AnyAsync(l => l.Details!.Contains(SecretText)));
    }

    [Fact]
    public async Task After_24_hours_note_can_be_edited_but_not_deleted()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        var note = await CreateAsync(client, Request());
        await using (var db = fixture.CreateContext())
        {
            await db.MeetingNotes.Where(n => n.Id == note.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.CreatedAt, DateTime.UtcNow.AddHours(-25)));
        }

        var listed = Assert.Single((await GetListAsync(client, NotesUrl(_seed.Mehmet))).Items);
        Assert.True(listed.CanEdit);
        Assert.False(listed.CanDelete);

        var delete = await client.DeleteAsync($"/api/meeting-notes/{note.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
        Assert.Contains("24 saat", (await delete.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"/api/meeting-notes/{note.Id}", Request(), TestUsers.Json)).StatusCode);

        await using var check = fixture.CreateContext();
        Assert.True(await check.MeetingNotes.AnyAsync(n => n.Id == note.Id));
    }

    [Fact]
    public async Task Invalid_requests_return_400_with_turkish_message()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        async Task<string?> PostInvalid(object body)
        {
            var response = await client.PostAsJsonAsync(NotesUrl(_seed.Mehmet), body, TestUsers.Json);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title;
        }

        Assert.Equal("Görüşme tarihi ileri bir tarih olamaz.", await PostInvalid(Request() with { MeetingDate = Today.AddDays(1) }));
        Assert.Equal("Görüşme özeti boş olamaz.", await PostInvalid(Request() with { Summary = "  " }));
        Assert.Equal("Sonraki görüşme tarihi yalnızca takip işareti konulduğunda girilebilir.",
            await PostInvalid(Request() with { NextMeetingDate = Today.AddDays(3) }));
        Assert.Equal("Takip nedenini yazın.", await PostInvalid(Request() with { RequiresFollowUp = true, FollowUpReason = "  " }));

        // Tanımsız enum metni JSON aşamasında reddedilir
        await PostInvalid(new { meetingDate = Today, meetingType = "Bilinmeyen", topic = "Other", summary = "x" });

        await using var db = fixture.CreateContext();
        Assert.False(await db.MeetingNotes.AnyAsync());
    }

    [Fact]
    public async Task Unknown_student_or_note_returns_404()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/students/999999/meeting-notes")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync("/api/meeting-notes/999999", Request(), TestUsers.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/meeting-notes/999999")).StatusCode);
    }

    [Fact]
    public async Task Student_list_shows_last_meeting_date_by_role()
    {
        await AddNoteAsync(_seed.Mehmet, _seed.A1, Today.AddDays(-20), shared: true);
        await AddNoteAsync(_seed.Mehmet, _seed.A1, Today.AddDays(-5), shared: false);

        async Task<IReadOnlyList<StudentListItem>> ListFor(string userName)
        {
            var client = await TestUsers.ClientForAsync(fixture.Factory, userName);
            return (await client.GetFromJsonAsync<PagedResult<StudentListItem>>("/api/students", TestUsers.Json))!.Items;
        }

        var advisorView = await ListFor(AdvisorA1);
        Assert.Equal(Today.AddDays(-5), advisorView.Single(s => s.Id == _seed.Mehmet.Id).LastMeetingDate);
        Assert.Null(advisorView.Single(s => s.Id == _seed.Elif.Id).LastMeetingDate);          // görüşme yok

        Assert.Equal(Today.AddDays(-20), Assert.Single(await ListFor(StudentUser)).LastMeetingDate);   // yalnızca paylaşılan
        // Bölüm başkanı danışmanın gördüğünü görür: paylaşılmamışlar dahil en son görüşme
        Assert.Equal(Today.AddDays(-5), (await ListFor("bolum.admin")).Single(s => s.Id == _seed.Mehmet.Id).LastMeetingDate);
    }

    // ---- yardımcılar ----

    private static string NotesUrl(Student student) => $"/api/students/{student.Id}/meeting-notes";

    private const string SharedNotesUrl = "/api/student/meeting-notes";

    private static async Task<SharedNoteList> GetSharedAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SharedNoteList>(TestUsers.Json))!;
    }

    /// <summary>Nota "bu görüşmede ele alındı" olarak bağlı bir uyarı ekler (dönem de oluşturulur).</summary>
    private async Task LinkAlertAsync(Student student, int noteId)
    {
        await using var db = fixture.CreateContext();
        var term = new Term { AcademicYear = "2026-2027", Season = TermSeason.Fall, StartDate = Today.AddDays(-60), EndDate = Today.AddDays(60) };
        db.Alerts.Add(new Alert
        {
            StudentId = student.Id, Type = AlertType.LowGpa, Term = term, CreatedAt = DateTime.UtcNow,
            DiscussedAt = DateTime.UtcNow, DiscussedInMeetingNoteId = noteId
        });
        await db.SaveChangesAsync();
    }

    private static MeetingNoteRequest Request() => new(
        Today.AddDays(-1), MeetingType.InPerson, MeetingTopic.AcademicStatus, "Akademik durum konuşuldu.",
        null, null, IsSharedWithStudent: false, RequiresFollowUp: false, NextMeetingDate: null);

    /// <summary>API üzerinden Mehmet'e not ekler.</summary>
    private async Task<MeetingNoteItem> CreateAsync(HttpClient client, MeetingNoteRequest request)
    {
        var response = await client.PostAsJsonAsync(NotesUrl(_seed.Mehmet), request, TestUsers.Json);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<MeetingNoteItem>(TestUsers.Json))!;
    }

    private static async Task<MeetingNoteList> GetListAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<MeetingNoteList>(TestUsers.Json))!;
    }

    /// <summary>API'yi atlayarak doğrudan veritabanına not ekler (audit'siz; listeleme testleri için).</summary>
    private async Task<int> AddNoteAsync(Student student, Advisor advisor, DateOnly date, bool shared = false, DateOnly? followUp = null)
    {
        await using var db = fixture.CreateContext();
        var note = new MeetingNote
        {
            StudentId = student.Id, AdvisorId = advisor.Id, AuthorTitle = advisor.Title,
            AuthorFullName = $"{advisor.FirstName} {advisor.LastName}", MeetingDate = date, MeetingType = MeetingType.Online,
            Topic = MeetingTopic.Other, Summary = $"Not {date}", IsSharedWithStudent = shared,
            RequiresFollowUp = followUp is not null, NextMeetingDate = followUp, CreatedAt = DateTime.UtcNow,
            FollowUpReason = followUp is not null ? FollowUpReasonText : null
        };
        db.MeetingNotes.Add(note);
        await db.SaveChangesAsync();
        return note.Id;
    }

    /// <summary>Danışman değişikliği: yalnızca OBİS senkronizasyonuyla gelir (6.2).</summary>
    private Task ReassignAsync(Student student, Advisor to) => TestObis.ReassignAsync(fixture.Factory, [student.Id], to.Id);

    private sealed record Seed(Student Mehmet, Student Elif, Student Zeynep, Advisor A1, Advisor A2, string A1UserId, string A2UserId);

    /// <summary>BM bölümü: A1'in öğrencileri Mehmet ve Elif, A2'nin öğrencisi Zeynep.</summary>
    private async Task<Seed> SeedAsync()
    {
        await using var db = fixture.CreateContext();
        var bm = new Department { Code = "BM", Name = "Bilgisayar Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var a1 = TestData.Advisor("A1", bm);
        var a2 = TestData.Advisor("A2", bm);
        var mehmet = TestData.Student("220201034", bm);
        var elif = TestData.Student("230201012", bm);
        var zeynep = TestData.Student("220201112", bm);
        db.AddRange(a1, a2, mehmet, elif, zeynep);
        db.AdvisorAssignments.AddRange(TestData.Assignment(mehmet, a1), TestData.Assignment(elif, a1), TestData.Assignment(zeynep, a2));
        await db.SaveChangesAsync();

        var a1User = await TestUsers.CreateAsync(fixture.Factory, AdvisorA1, Roles.Advisor, advisorId: a1.Id);
        var a2User = await TestUsers.CreateAsync(fixture.Factory, AdvisorA2, Roles.Advisor, advisorId: a2.Id);
        await TestUsers.CreateAsync(fixture.Factory, StudentUser, Roles.Student, studentId: mehmet.Id);
        await TestUsers.CreateAsync(fixture.Factory, "bolum.admin", Roles.DepartmentAdmin, departmentId: bm.Id);
        await TestUsers.CreateAsync(fixture.Factory, "sistem.admin", Roles.SystemAdmin);

        return new Seed(mehmet, elif, zeynep, a1, a2, a1User.Id, a2User.Id);
    }
}
