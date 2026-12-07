using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Emails;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>Danışmanın öğrencilere mail göndermesi, şablonlar, gönderim kuyruğu ve son gün hatırlatması (8.7).</summary>
[Collection(DatabaseCollection.Name)]
public class EmailsApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string AdvisorA1 = "ayse.kaya";
    private const string AdvisorA2 = "veli.demir";
    private const string StudentMehmet = "220201034";
    private const string StudentElif = "230201012";

    private static DateOnly Today => TestClock.Today;

    private Seed _seed = null!;
    private FakeEmailSender Sent => fixture.Factory.Emails;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        _seed = await SeedAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // --- Gönderim ---

    [Fact]
    public async Task Advisor_mails_selected_student_which_is_queued_then_sent_with_reply_to_advisor()
    {
        var advisor = await Client(AdvisorA1);

        var batch = await SendAsync(advisor, Compose([_seed.Mehmet.Id], "Görüşme, {ad}", "Merhaba {ad} {soyad} ({ogrenciNo}),\r\n\r\n{bolum}\n{danisman}"));

        Assert.Equal((1, 1, 1, 0), (batch.StudentCount, batch.MessageCount, batch.PendingCount, batch.SentCount));
        Assert.Empty(Sent.Sent);   // istek maili göndermez, kuyruğa yazar

        Assert.Equal(1, await DispatchAsync());
        var mail = Assert.Single(Sent.Sent);
        Assert.Equal(_seed.Mehmet.Email, mail.To);
        Assert.Equal(_seed.A1.Email, mail.ReplyTo);
        Assert.Equal("Görüşme, Test", mail.Subject);
        Assert.StartsWith($"Merhaba Test {StudentMehmet} ({StudentMehmet}),\n\nBilgisayar Mühendisliği\nDr. Öğr. Üyesi Test A1", mail.Body);
        Assert.Contains("Dr. Öğr. Üyesi Test A1 tarafından gönderildi", mail.Body);

        var detail = (await advisor.GetFromJsonAsync<EmailBatchDetail>($"/api/emails/{batch.Id}", TestUsers.Json))!;
        Assert.Equal((EmailStatus.Sent, 1), (Assert.Single(detail.Messages).Status, detail.Batch.SentCount));
        Assert.Equal("Merhaba {ad} {soyad} ({ogrenciNo}),\n\n{bolum}\n{danisman}", detail.Body);

        // KVKK: işlem kaydında sayı ve seçim var, konu ve metin yok
        await using var db = fixture.CreateContext();
        var log = await db.AuditLogs.SingleAsync(l => l.Action == AuditActions.EmailSent);
        Assert.Contains("1 öğrenci, 1 mail; adres=School", log.Details);
        Assert.DoesNotContain("Görüşme", log.Details);
        Assert.DoesNotContain("Merhaba", log.Details);
    }

    [Fact]
    public async Task Personal_address_comes_only_from_submitted_form_and_falls_back_to_school()
    {
        await AddFormAsync(_seed.Mehmet, "mehmet@example.com", submitted: true);
        await AddFormAsync(_seed.Elif, "elif@example.com", submitted: false);   // taslaktaki adres kullanılmaz
        var advisor = await Client(AdvisorA1);
        var both = Compose([_seed.Mehmet.Id, _seed.Elif.Id], "Duyuru", "Merhaba {ad}", EmailAddressChoice.Both);

        var preview = await PreviewAsync(advisor, both);
        Assert.Equal((2, 3, 1), (preview.StudentCount, preview.MessageCount, preview.MissingPersonalCount));
        Assert.Equal($"Test {StudentMehmet}", preview.SampleStudentName);
        Assert.StartsWith("Merhaba Test", preview.SampleBody);

        await SendAsync(advisor, both with { AddressChoice = EmailAddressChoice.Personal });
        await DispatchAsync();
        Assert.Equal([_seed.Elif.Email, "mehmet@example.com"], Sent.Sent.Select(m => m.To).Order(StringComparer.Ordinal));

        await using var db = fixture.CreateContext();
        Assert.Equal([(_seed.Elif.Id, false), (_seed.Mehmet.Id, true)],
            await db.EmailMessages.OrderBy(m => m.StudentId == _seed.Mehmet.Id).Select(m => ValueTuple.Create(m.StudentId, m.IsPersonalAddress)).ToListAsync());
    }

    [Fact]
    public async Task Without_student_ids_the_list_filters_choose_the_recipients()
    {
        var advisor = await Client(AdvisorA1);
        var all = Compose(null, "Duyuru", "Merhaba {ad}");

        // Filtresiz: danışmanın aktif öğrencileri (başka danışmanın öğrencisi Zeynep yok)
        Assert.Equal(2, (await PreviewAsync(advisor, all)).StudentCount);
        var filtered = await PreviewAsync(advisor, all, $"?search={StudentElif}");
        Assert.Equal((1, $"Test {StudentElif}"), (filtered.StudentCount, filtered.SampleStudentName));

        var response = await advisor.PostAsJsonAsync("/api/emails/preview?search=999999", all, TestUsers.Json);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var batch = await SendAsync(advisor, all, $"?search={StudentElif}");
        Assert.Equal(1, batch.StudentCount);
        await using var db = fixture.CreateContext();
        Assert.Contains("alıcılar=filtre (ara=(var))", (await db.AuditLogs.SingleAsync(l => l.Action == AuditActions.EmailSent)).Details);
    }

    [Fact]
    public async Task Mail_is_validated_and_only_for_active_advisees()
    {
        var advisor = await Client(AdvisorA1);
        async Task<HttpStatusCode> Post(EmailComposeRequest request) =>
            (await advisor.PostAsJsonAsync("/api/emails", request, TestUsers.Json)).StatusCode;

        Assert.Equal(HttpStatusCode.BadRequest, await Post(Compose([_seed.Mehmet.Id], " ", "Metin")));
        Assert.Equal(HttpStatusCode.BadRequest, await Post(Compose([_seed.Mehmet.Id], "Konu", "  ")));
        Assert.Equal(HttpStatusCode.BadRequest, await Post(Compose([_seed.Mehmet.Id], "Konu\nikinci", "Metin")));
        Assert.Equal(HttpStatusCode.BadRequest, await Post(Compose([_seed.Mehmet.Id], "Konu", "Merhaba {isim}")));
        Assert.Equal(HttpStatusCode.BadRequest, await Post(Compose([_seed.Mehmet.Id], "Konu", new string('a', 5001))));
        Assert.Equal(HttpStatusCode.BadRequest, await Post(Compose([], "Konu", "Metin")));
        // Zeynep başka danışmanın öğrencisi
        Assert.Equal(HttpStatusCode.Forbidden, await Post(Compose([_seed.Mehmet.Id, _seed.Zeynep.Id], "Konu", "Metin")));

        foreach (var user in new[] { "bolum.admin", StudentMehmet, "sistem.admin" })
        {
            var client = await Client(user);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await client.PostAsJsonAsync("/api/emails", Compose([_seed.Mehmet.Id], "Konu", "Metin"), TestUsers.Json)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/email-templates")).StatusCode);
        }

        await using var db = fixture.CreateContext();
        Assert.False(await db.EmailBatches.AnyAsync());
    }

    [Fact]
    public async Task Sending_is_refused_when_mail_is_disabled()
    {
        var token = (await Client(AdvisorA1)).DefaultRequestHeaders.Authorization!;
        await using var disabled = fixture.Factory.WithWebHostBuilder(b => b.UseSetting("Email:Enabled", "false"));
        var client = disabled.CreateClient();
        client.DefaultRequestHeaders.Authorization = token;

        Assert.False((await client.GetFromJsonAsync<EmailStatusInfo>("/api/emails/status", TestUsers.Json))!.Enabled);
        var response = await client.PostAsJsonAsync("/api/emails", Compose([_seed.Mehmet.Id], "Konu", "Metin"), TestUsers.Json);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    // --- Kuyruk ---

    [Fact]
    public async Task Failed_mail_is_retried_then_marked_failed()
    {
        var advisor = await Client(AdvisorA1);
        var batch = await SendAsync(advisor, Compose([_seed.Mehmet.Id, _seed.Elif.Id], "Konu", "Metin"));
        Sent.FailFor[_seed.Mehmet.Email] = true;

        Assert.Equal(1, await DispatchAsync());   // Elif gider, Mehmet yeniden denenecek
        await using (var db = fixture.CreateContext())
        {
            var failing = await db.EmailMessages.SingleAsync(m => m.StudentId == _seed.Mehmet.Id);
            Assert.Equal((EmailStatus.Pending, 1), (failing.Status, failing.Attempts));
            Assert.True(failing.NextAttemptAt > DateTime.UtcNow.AddMinutes(4));
            Assert.Equal("InvalidOperationException: Sunucu maili reddetti (test).", failing.LastError);
        }
        Assert.Equal(0, await DispatchAsync());   // zamanı gelmedi

        for (var i = 0; i < 2; i++)
        {
            await using var db = fixture.CreateContext();
            await db.EmailMessages.ExecuteUpdateAsync(u => u.SetProperty(m => m.NextAttemptAt, DateTime.UtcNow.AddMinutes(-1)));
            await DispatchAsync();
        }

        var detail = (await advisor.GetFromJsonAsync<EmailBatchDetail>($"/api/emails/{batch.Id}", TestUsers.Json))!;
        Assert.Equal((1, 1, 0), (detail.Batch.SentCount, detail.Batch.FailedCount, detail.Batch.PendingCount));
        Assert.Equal((EmailStatus.Failed, 3), (detail.Messages[0].Status, detail.Messages[0].Attempts));   // gönderilemeyen önce
    }

    [Fact]
    public async Task Advisor_sees_only_own_batches_and_student_mails_follow_detail_access()
    {
        var batch = await SendAsync(await Client(AdvisorA1), Compose([_seed.Mehmet.Id], "Görüşme", "Merhaba {ad}"));
        var other = await Client(AdvisorA2);

        Assert.Equal(0, (await other.GetFromJsonAsync<PagedResult<EmailBatchItem>>("/api/emails", TestUsers.Json))!.TotalCount);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync($"/api/emails/{batch.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync("/api/emails/999999")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync($"/api/students/{_seed.Mehmet.Id}/emails")).StatusCode);

        foreach (var user in new[] { AdvisorA1, "bolum.admin" })
        {
            var list = (await (await Client(user)).GetFromJsonAsync<PagedResult<StudentEmailItem>>(
                $"/api/students/{_seed.Mehmet.Id}/emails", TestUsers.Json))!;
            var item = Assert.Single(list.Items);
            Assert.Equal(("Görüşme", "Dr. Öğr. Üyesi Test A1"), (item.Subject, item.AdvisorName));
            Assert.StartsWith("Merhaba Test", item.Body);
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await (await Client(StudentMehmet)).GetAsync($"/api/students/{_seed.Mehmet.Id}/emails")).StatusCode);
    }

    // --- Şablonlar ---

    [Fact]
    public async Task Advisor_manages_own_templates_next_to_built_in_ones()
    {
        var advisor = await Client(AdvisorA1);
        var list = await TemplatesAsync(advisor);
        Assert.Equal(BuiltInEmailTemplates.All.Count, list.Count);
        Assert.All(list, t => Assert.True(t.BuiltIn));

        var response = await advisor.PostAsJsonAsync("/api/email-templates", new EmailTemplateRequest(" Staj ", "Staj, {ad}", "Merhaba {ad}"), TestUsers.Json);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<EmailTemplateItem>(TestUsers.Json))!;
        Assert.Equal(("Staj", false, created.Id.ToString()), (created.Name, created.BuiltIn, created.Key));

        Assert.Equal(HttpStatusCode.BadRequest,
            (await advisor.PostAsJsonAsync("/api/email-templates", new EmailTemplateRequest("A", "Konu", "{bilinmeyen}"), TestUsers.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await advisor.PostAsJsonAsync("/api/email-templates", new EmailTemplateRequest("", "Konu", "Metin"), TestUsers.Json)).StatusCode);

        var other = await Client(AdvisorA2);
        Assert.DoesNotContain(await TemplatesAsync(other), t => !t.BuiltIn);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await other.PutAsJsonAsync($"/api/email-templates/{created.Id}", new EmailTemplateRequest("X", "Y", "Z"), TestUsers.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.DeleteAsync($"/api/email-templates/{created.Id}")).StatusCode);

        var updated = await advisor.PutAsJsonAsync($"/api/email-templates/{created.Id}", new EmailTemplateRequest("Staj 2", "Konu", "Metin"), TestUsers.Json);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Contains(await TemplatesAsync(advisor), t => t.Name == "Staj 2" && !t.BuiltIn);

        Assert.Equal(HttpStatusCode.NoContent, (await advisor.DeleteAsync($"/api/email-templates/{created.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await advisor.DeleteAsync($"/api/email-templates/{created.Id}")).StatusCode);
    }

    // --- Son gün hatırlatması ---

    [Fact]
    public async Task Reminder_goes_once_to_students_who_have_not_uploaded()
    {
        var due = await AddCategoryAsync("Staj defteri", Today.AddDays(-5), Today.AddDays(2), _seed.Mehmet, _seed.Elif);
        await AddCategoryAsync("Bugün açıldı", Today, Today.AddDays(1), _seed.Mehmet);
        await AddCategoryAsync("Daha erken", Today.AddDays(-5), Today.AddDays(5), _seed.Mehmet);
        await AddCategoryAsync("Kapatıldı", Today.AddDays(-5), Today.AddDays(1), _seed.Mehmet, closed: true);
        await using (var db = fixture.CreateContext())
        {
            db.Documents.Add(new Document
            {
                StudentId = _seed.Mehmet.Id, Type = DocumentType.Category, DocumentCategoryId = due, OriginalFileName = "a.pdf",
                StoredFileName = Guid.NewGuid().ToString("N"), ContentType = "application/pdf", SizeBytes = 10,
                Status = DocumentStatus.Pending, UploadedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        Assert.Equal(1, await WithDispatcher(d => d.QueueDueRemindersAsync()));
        Assert.Equal(0, await WithDispatcher(d => d.QueueDueRemindersAsync()));   // ikinci kez gitmez
        await DispatchAsync();

        var mail = Assert.Single(Sent.Sent);
        Assert.Equal(_seed.Elif.Email, mail.To);
        Assert.Contains("\"Staj defteri\"", mail.Subject);
        Assert.Contains("Merhaba Test,", mail.Body);
        Assert.Contains("otomatik gönderildi", mail.Body);

        // Danışmanın gönderimlerinde hatırlatma olarak görünür
        var list = (await (await Client(AdvisorA1)).GetFromJsonAsync<PagedResult<EmailBatchItem>>("/api/emails", TestUsers.Json))!;
        var batch = Assert.Single(list.Items);
        Assert.Equal((EmailKind.DeadlineReminder, "Staj defteri", 1), (batch.Kind, batch.CategoryName, batch.SentCount));
    }

    [Fact]
    public async Task Old_sent_mails_are_deleted_after_retention()
    {
        var advisor = await Client(AdvisorA1);
        await SendAsync(advisor, Compose([_seed.Mehmet.Id], "Eski", "Metin"));
        await DispatchAsync();
        await SendAsync(advisor, Compose([_seed.Elif.Id], "Yeni", "Metin"));
        await using (var db = fixture.CreateContext())
        {
            await db.EmailBatches.Where(b => b.Subject == "Eski").ExecuteUpdateAsync(u => u.SetProperty(b => b.CreatedAt, DateTime.UtcNow.AddDays(-400)));
        }

        Assert.Equal(1, await WithDispatcher(d => d.DeleteExpiredAsync()));

        await using var check = fixture.CreateContext();
        Assert.Equal(["Yeni"], await check.EmailBatches.Select(b => b.Subject).ToListAsync());
    }

    // --- Yardımcılar ---

    private Task<HttpClient> Client(string user) => TestUsers.ClientForAsync(fixture.Factory, user);

    private static EmailComposeRequest Compose(IReadOnlyList<int>? ids, string subject, string body,
        EmailAddressChoice choice = EmailAddressChoice.School) => new(ids, subject, body, choice);

    private static async Task<EmailBatchItem> SendAsync(HttpClient advisor, EmailComposeRequest request, string query = "")
    {
        var response = await advisor.PostAsJsonAsync("/api/emails" + query, request, TestUsers.Json);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<EmailBatchItem>(TestUsers.Json))!;
    }

    private static async Task<EmailPreview> PreviewAsync(HttpClient advisor, EmailComposeRequest request, string query = "")
    {
        var response = await advisor.PostAsJsonAsync("/api/emails/preview" + query, request, TestUsers.Json);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<EmailPreview>(TestUsers.Json))!;
    }

    private static async Task<List<EmailTemplateItem>> TemplatesAsync(HttpClient advisor) =>
        (await advisor.GetFromJsonAsync<List<EmailTemplateItem>>("/api/email-templates", TestUsers.Json))!;

    private Task<int> DispatchAsync() => WithDispatcher(d => d.DispatchPendingAsync(100));

    private async Task<int> WithDispatcher(Func<IEmailDispatcher, Task<int>> action)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<IEmailDispatcher>());
    }

    private async Task AddFormAsync(Student student, string personalEmail, bool submitted)
    {
        await using var db = fixture.CreateContext();
        db.StudentInfoForms.Add(new StudentInfoForm
        {
            StudentId = student.Id, PersonalEmail = personalEmail, SubmittedAt = submitted ? DateTime.UtcNow : null
        });
        await db.SaveChangesAsync();
    }

    private async Task<int> AddCategoryAsync(string name, DateOnly opensOn, DateOnly closesOn, Student student, Student? second = null,
        bool closed = false)
    {
        await using var db = fixture.CreateContext();
        var category = new DocumentCategory
        {
            AdvisorId = _seed.A1.Id, Name = name, OpensOn = opensOn, ClosesOn = closesOn, CreatedAt = DateTime.UtcNow,
            ClosedAt = closed ? DateTime.UtcNow : null,
            Students = new[] { student, second }.OfType<Student>()
                .Select(s => new DocumentCategoryStudent { StudentId = s.Id, AddedAt = DateTime.UtcNow }).ToList()
        };
        db.DocumentCategories.Add(category);
        await db.SaveChangesAsync();
        return category.Id;
    }

    private sealed record Seed(Student Mehmet, Student Elif, Student Zeynep, Advisor A1, Advisor A2);

    private async Task<Seed> SeedAsync()
    {
        await using var db = fixture.CreateContext();
        var bm = new Department { Code = "BM", Name = "Bilgisayar Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var a1 = TestData.Advisor("A1", bm);
        var a2 = TestData.Advisor("A2", bm);
        var mehmet = TestData.Student(StudentMehmet, bm);
        var elif = TestData.Student(StudentElif, bm);
        var zeynep = TestData.Student("220201112", bm);
        db.AddRange(a1, a2, mehmet, elif, zeynep);
        db.AdvisorAssignments.AddRange(TestData.Assignment(mehmet, a1), TestData.Assignment(elif, a1), TestData.Assignment(zeynep, a2));
        await db.SaveChangesAsync();

        await TestUsers.CreateAsync(fixture.Factory, AdvisorA1, Roles.Advisor, advisorId: a1.Id);
        await TestUsers.CreateAsync(fixture.Factory, AdvisorA2, Roles.Advisor, advisorId: a2.Id);
        await TestUsers.CreateAsync(fixture.Factory, StudentMehmet, Roles.Student, studentId: mehmet.Id);
        await TestUsers.CreateAsync(fixture.Factory, "bolum.admin", Roles.DepartmentAdmin, departmentId: bm.Id);
        await TestUsers.CreateAsync(fixture.Factory, "sistem.admin", Roles.SystemAdmin);
        return new Seed(mehmet, elif, zeynep, a1, a2);
    }
}
