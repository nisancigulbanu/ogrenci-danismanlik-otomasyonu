using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Auth;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>KVKK (9.3): maddeli onay, metinler, kendi durumum, onam PDF'i, rızanın geri alınması, danışmandaki rozet.</summary>
[Collection(DatabaseCollection.Name)]
public class KvkkConsentApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private TestUsers.People _people = null!;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        _people = await TestUsers.SeedPeopleAsync(fixture);
        await using var db = fixture.CreateContext();
        db.AdvisorAssignments.Add(new AdvisorAssignment
        {
            StudentId = _people.StudentId, AdvisorId = _people.AdvisorId, StartDate = new DateOnly(2022, 9, 1)
        });
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task All_texts_and_items_are_readable_without_login()
    {
        var docs = (await fixture.Factory.CreateClient().GetFromJsonAsync<KvkkDocuments>("/api/kvkk/documents", TestUsers.Json))!;

        Assert.Equal("4.0", docs.Version);
        Assert.Contains("Açık Rıza", docs.ExplicitConsent.Title);
        Assert.Contains("Gizlilik", docs.StaffConfidentiality.Title);
        Assert.Contains("od_refresh", docs.Cookies.Content);
        Assert.Equal(["notice", "advisor-access", "special-data", "scholarship"], docs.StudentItems.Select(i => i.Key));
        Assert.Equal(["notice", "confidentiality"], docs.StaffItems.Select(i => i.Key));
    }

    [Fact]
    public async Task Student_cannot_enter_without_every_item_and_each_item_is_recorded()
    {
        var login = await TestUsers.LoginAsync(fixture.Factory, TestUsers.StudentEmail);
        var client = TestUsers.AuthorizedClient(fixture.Factory, login.AccessToken);

        // Eksik madde (sağlık verisi işaretlenmemiş): 400, hesap hâlâ onay bekler
        var partial = await client.PostAsJsonAsync("/api/kvkk/consent", new KvkkConsentRequest(["notice", "advisor-access", "scholarship"]));
        Assert.Equal(HttpStatusCode.BadRequest, partial.StatusCode);
        Assert.Contains("1 madde eksik", await partial.Content.ReadAsStringAsync());
        // Personel maddeleri öğrenciye yetmez
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/kvkk/consent", TestUsers.StaffConsent)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/kvkk/consent", new KvkkConsentRequest(null))).StatusCode);

        var ok = await client.PostAsJsonAsync("/api/kvkk/consent", TestUsers.StudentConsent);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.False((await ok.Content.ReadFromJsonAsync<AuthResponse>(TestUsers.Json))!.User.KvkkConsentRequired);

        await using var db = fixture.CreateContext();
        var records = await db.ConsentRecords.Where(c => c.StudentId == _people.StudentId).ToListAsync();
        Assert.Equal(4, records.Count);
        Assert.All(records, r => Assert.True(r.Granted && r.Version == "4.0"));
    }

    [Fact]
    public async Task Advisor_sees_consent_status_badge_of_the_student()
    {
        Assert.Equal(ConsentStatus.Pending, await StatusSeenByAdvisorAsync());

        var student = await ConsentedStudentAsync();
        Assert.Equal(ConsentStatus.Given, await StatusSeenByAdvisorAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await student.PostAsJsonAsync("/api/kvkk/me/withdraw", new WithdrawConsentRequest(true))).StatusCode);
        Assert.Equal(ConsentStatus.Withdrawn, await StatusSeenByAdvisorAsync());
    }

    [Fact]
    public async Task Staff_gives_confidentiality_pledge_and_downloads_it()
    {
        var login = await TestUsers.LoginAsync(fixture.Factory, TestUsers.AdvisorEmail);
        var consent = await TestUsers.AuthorizedClient(fixture.Factory, login.AccessToken).PostAsJsonAsync("/api/kvkk/consent", TestUsers.StaffConsent);
        var client = TestUsers.AuthorizedClient(fixture.Factory, (await consent.Content.ReadFromJsonAsync<AuthResponse>(TestUsers.Json))!.AccessToken);

        var mine = (await client.GetFromJsonAsync<MyConsent>("/api/kvkk/me", TestUsers.Json))!;
        Assert.False(mine.IsStudent);
        Assert.Equal("4.0", mine.ConsentedVersion);
        Assert.Contains(mine.History, h => h.Kind == ConsentKind.StaffConfidentiality && h.Granted);

        var pdf = await client.GetAsync("/api/kvkk/me/pdf");
        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString((await pdf.Content.ReadAsByteArrayAsync())[..4]));

        // Personelin taahhüdü geri alınmaz (görevin şartı)
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/kvkk/me/withdraw", new WithdrawConsentRequest(true))).StatusCode);
    }

    [Fact]
    public async Task Withdrawing_deletes_form_scholarships_and_photo_and_closes_sessions()
    {
        var student = await ConsentedStudentAsync(withRefresh: true);
        var photo = new MultipartFormDataContent();
        var file = new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xE0, 5, 6, 7, 8, 9]);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        photo.Add(file, "File", "foto.jpg");
        Assert.Equal(HttpStatusCode.OK, (await student.PutAsync("/api/student/photo", photo)).StatusCode);
        await using (var seed = fixture.CreateContext())
        {
            seed.StudentInfoForms.Add(new StudentInfoForm { StudentId = _people.StudentId, MobilePhone = "0532 000 00 00" });
            seed.StudentScholarships.Add(new StudentScholarship
            {
                StudentId = _people.StudentId, Type = ScholarshipType.KykScholarship, MonthlyAmount = 3000, CreatedAt = DateTime.UtcNow
            });
            await seed.SaveChangesAsync();
        }

        // Onaysız geri alma olmaz
        Assert.Equal(HttpStatusCode.BadRequest, (await student.PostAsJsonAsync("/api/kvkk/me/withdraw", new WithdrawConsentRequest(false))).StatusCode);
        var withdraw = await student.PostAsJsonAsync("/api/kvkk/me/withdraw", new WithdrawConsentRequest(true));
        Assert.Equal(HttpStatusCode.NoContent, withdraw.StatusCode);

        await using var db = fixture.CreateContext();
        Assert.False(await db.StudentInfoForms.AnyAsync(f => f.StudentId == _people.StudentId));
        Assert.False(await db.StudentScholarships.AnyAsync(s => s.StudentId == _people.StudentId));
        Assert.False(await db.StudentPhotos.AnyAsync(p => p.StudentId == _people.StudentId));
        Assert.Equal(3, await db.ConsentRecords.CountAsync(c => c.StudentId == _people.StudentId && !c.Granted));
        Assert.False(await db.RefreshTokens.AnyAsync(t => t.User.StudentId == _people.StudentId && t.RevokedAt == null));
        var log = await db.AuditLogs.SingleAsync(l => l.Action == AuditActions.KvkkConsentWithdrawn);
        Assert.Contains("bilgi formu", log.Details);
        Assert.DoesNotContain("0532", log.Details);

        // Yeniden girişte onay ekranı
        var again = await TestUsers.LoginAsync(fixture.Factory, TestUsers.StudentEmail);
        Assert.True(again.User.KvkkConsentRequired);
    }

    private async Task<HttpClient> ConsentedStudentAsync(bool withRefresh = false)
    {
        var login = await TestUsers.LoginAsync(fixture.Factory, TestUsers.StudentEmail);
        var consent = await TestUsers.AuthorizedClient(fixture.Factory, login.AccessToken)
            .PostAsJsonAsync("/api/kvkk/consent", TestUsers.StudentConsent);
        var auth = (await consent.Content.ReadFromJsonAsync<AuthResponse>(TestUsers.Json))!;
        Assert.False(withRefresh && string.IsNullOrEmpty(auth.RefreshToken));
        return TestUsers.AuthorizedClient(fixture.Factory, auth.AccessToken);
    }

    private async Task<ConsentStatus> StatusSeenByAdvisorAsync()
    {
        var login = await TestUsers.LoginAsync(fixture.Factory, TestUsers.AdvisorEmail);
        var client = TestUsers.AuthorizedClient(fixture.Factory, login.AccessToken);
        if (login.User.KvkkConsentRequired)
        {
            var consent = await client.PostAsJsonAsync("/api/kvkk/consent", TestUsers.StaffConsent);
            client = TestUsers.AuthorizedClient(fixture.Factory, (await consent.Content.ReadFromJsonAsync<AuthResponse>(TestUsers.Json))!.AccessToken);
        }
        var detail = (await client.GetFromJsonAsync<StudentDetail>($"/api/students/{_people.StudentId}", TestUsers.Json))!;
        return detail.ConsentStatus;
    }
}
