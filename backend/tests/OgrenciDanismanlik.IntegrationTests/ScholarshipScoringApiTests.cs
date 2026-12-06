using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.InfoForms;
using OgrenciDanismanlik.Application.Scholarships;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>Burs puanlaması ve ayarları (5.7): uçlar, bölüm bazlı ayarlar ve yetki.</summary>
[Collection(DatabaseCollection.Name)]
public class ScholarshipScoringApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string SettingsUrl = "/api/settings/scholarship-scoring";
    private int _mehmetId;
    private int _zeynepId;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        await using var db = fixture.CreateContext();
        var bm = new Department { Code = "BM", Name = "Bilgisayar Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var ee = new Department { Code = "EE", Name = "Elektrik-Elektronik Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var a1 = TestData.Advisor("A1", bm);
        var a2 = TestData.Advisor("A2", bm);
        var mehmet = TestData.Student("220201034", bm);
        var zeynep = TestData.Student("220201112", bm);
        mehmet.HasDisciplinaryPenalty = true;
        db.AddRange(ee, a1, a2, mehmet, zeynep);
        db.AdvisorAssignments.AddRange(TestData.Assignment(mehmet, a1), TestData.Assignment(zeynep, a2));
        await db.SaveChangesAsync();
        _mehmetId = mehmet.Id;
        _zeynepId = zeynep.Id;

        await TestUsers.CreateAsync(fixture.Factory, "a1", Roles.Advisor, advisorId: a1.Id);
        await TestUsers.CreateAsync(fixture.Factory, "mehmet", Roles.Student, studentId: mehmet.Id);
        await TestUsers.CreateAsync(fixture.Factory, "bolum.admin", Roles.DepartmentAdmin, departmentId: bm.Id);
        await TestUsers.CreateAsync(fixture.Factory, "ee.admin", Roles.DepartmentAdmin, departmentId: ee.Id);
        await TestUsers.CreateAsync(fixture.Factory, "sistem.admin", Roles.SystemAdmin);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Department_admin_gets_default_settings_with_empty_minimum_wage()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");

        var response = (await client.GetFromJsonAsync<ScholarshipScoringSettingsResponse>(SettingsUrl, TestUsers.Json))!;

        Assert.Equal(ScholarshipScoringConfig.Defaults, response.Settings);
        Assert.Null(response.Settings.NetMinimumWage);
        Assert.Equal(60, response.Settings.NeedThreshold);
        Assert.Null(response.UpdatedAt);
    }

    [Fact]
    public async Task Without_minimum_wage_the_score_explains_what_is_missing()
    {
        await FillFormAsync();
        var client = await TestUsers.ClientForAsync(fixture.Factory, "a1");

        var score = (await client.GetFromJsonAsync<ScholarshipScore>(ScoreUrl(_mehmetId), TestUsers.Json))!;

        Assert.Null(score.Total);
        Assert.Contains("Net asgari ücret ayarlardan girilmeli", score.Reason);
        Assert.Equal(6, score.Categories.Count);
    }

    [Fact]
    public async Task Score_uses_the_saved_settings_form_scholarships_and_obis_data()
    {
        await FillFormAsync();
        await AddScholarshipAsync(ScholarshipType.KykLoan);
        var admin = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");
        var put = await admin.PutAsJsonAsync(SettingsUrl, ScholarshipScoringConfig.Defaults with { NetMinimumWage = 22_000m }, TestUsers.Json);
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        var score = (await (await TestUsers.ClientForAsync(fixture.Factory, "a1"))
            .GetFromJsonAsync<ScholarshipScore>(ScoreUrl(_mehmetId), TestUsers.Json))!;

        // 26.000 / 4 = 6.500 (%29,5) → 30; ailesi kirada + KYK yurdu → 11; 1 kardeş üniversitede → 4;
        // yalnızca KYK kredisi → 7; GANO 2,50 → 3. Toplam 30 + 0 + 11 + 4 + 7 + 3 = 55
        Assert.Equal([30, 0, 11, 4, 7, 3], score.Categories.Select(c => c.Points!.Value));
        Assert.Equal("kişi başı 6.500 TL, net asgari ücretin %29,5'i", score.Categories[0].Detail);
        Assert.Equal(55, score.Total);
        Assert.False(score.NeedsMealScholarship);
        Assert.Contains("Disiplin cezası var (OBİS)", score.Warnings);

        // Eşik düşürülünce aynı öğrenci "ihtiyacı var" olur (kod değişmeden)
        await admin.PutAsJsonAsync(SettingsUrl, ScholarshipScoringConfig.Defaults with { NetMinimumWage = 22_000m, NeedThreshold = 50 }, TestUsers.Json);
        var again = (await (await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin"))
            .GetFromJsonAsync<ScholarshipScore>(ScoreUrl(_mehmetId), TestUsers.Json))!;
        Assert.True(again.NeedsMealScholarship);
    }

    [Fact]
    public async Task Invalid_settings_return_field_errors_and_are_not_saved()
    {
        var admin = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");

        var response = await admin.PutAsJsonAsync(SettingsUrl,
            ScholarshipScoringConfig.Defaults with { IncomeBand2Percent = 10, FamilyRentPoints = 30 }, TestUsers.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = json.RootElement.GetProperty("errors").EnumerateObject().Select(p => p.Name).Order();
        Assert.Equal(["familyRentPoints", "incomeBand2Percent"], errors);
        await using var db = fixture.CreateContext();
        Assert.False(await db.ScholarshipScoringSettings.AnyAsync());
    }

    [Fact]
    public async Task Settings_are_per_department_and_changes_are_audited()
    {
        var bm = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");
        var ee = await TestUsers.ClientForAsync(fixture.Factory, "ee.admin");

        await bm.PutAsJsonAsync(SettingsUrl, ScholarshipScoringConfig.Defaults with { NetMinimumWage = 22_000m, NeedThreshold = 70 }, TestUsers.Json);

        var eeSettings = (await ee.GetFromJsonAsync<ScholarshipScoringSettingsResponse>(SettingsUrl, TestUsers.Json))!;
        Assert.Equal(60, eeSettings.Settings.NeedThreshold);
        var bmSettings = (await bm.GetFromJsonAsync<ScholarshipScoringSettingsResponse>(SettingsUrl, TestUsers.Json))!;
        Assert.Equal(70, bmSettings.Settings.NeedThreshold);
        Assert.NotNull(bmSettings.UpdatedAt);
        await using var db = fixture.CreateContext();
        Assert.True(await db.AuditLogs.AnyAsync(l => l.EntityType == nameof(ScholarshipScoringSettings) && l.Action == AuditActions.Created));
    }

    [Theory]
    [InlineData("a1")]
    [InlineData("mehmet")]
    [InlineData("sistem.admin")]
    public async Task Only_department_admin_manages_settings(string user)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, user);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(SettingsUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync(SettingsUrl, ScholarshipScoringConfig.Defaults, TestUsers.Json)).StatusCode);
    }

    [Fact]
    public async Task Score_view_is_audited()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(ScoreUrl(_mehmetId))).StatusCode);

        await using var db = fixture.CreateContext();
        Assert.True(await db.AuditLogs.AnyAsync(l => l.Action == AuditActions.StudentViewed && l.Details == "Burs puanı"
            && l.EntityId == _mehmetId.ToString()));
    }

    [Theory]
    [InlineData("a1")]            // Zeynep A2'nin öğrencisi
    [InlineData("ee.admin")]      // başka bölüm
    [InlineData("mehmet")]        // öğrenci kendi puanını da görmez (kullanıcı kararı)
    [InlineData("sistem.admin")]
    public async Task Others_cannot_see_the_score(string user)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, user);
        var studentId = user == "mehmet" ? _mehmetId : _zeynepId;

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(ScoreUrl(studentId))).StatusCode);
    }

    private static string ScoreUrl(int studentId) => $"/api/students/{studentId}/scholarship-score";

    private async Task FillFormAsync()
    {
        var student = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");
        var fields = InfoFormsApiTests.ValidFields() with
        {
            HouseholdSize = 4,
            HouseholdMonthlyIncome = 26_000m,
            FamilyHome = FamilyHome.Rented,
            Housing = StudentHousing.KykDormitory,
            SiblingCount = 1,
            SiblingsInUniversityOutOfCity = 1,
            SiblingsInHighSchool = 0,
            SiblingsInPrimarySchool = 0,
            ReceivesScholarship = false
        };
        var response = await student.PostAsJsonAsync("/api/student/info-form/submit", new InfoFormRequest(fields, true), TestUsers.Json);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task AddScholarshipAsync(ScholarshipType type)
    {
        var student = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");
        var response = await student.PostAsJsonAsync("/api/student/scholarships", new ScholarshipRequest(type, null, 3000m, null), TestUsers.Json);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }
}
