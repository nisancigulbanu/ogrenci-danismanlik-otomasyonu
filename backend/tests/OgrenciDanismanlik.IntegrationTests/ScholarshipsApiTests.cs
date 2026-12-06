using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.InfoForms;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>Burslar kurum kurum (5.5): satırlar, KYK kuralı, formla ilişki ve yetki.</summary>
[Collection(DatabaseCollection.Name)]
public class ScholarshipsApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string Url = "/api/student/scholarships";
    private const string FormUrl = "/api/student/info-form";
    private const string SubmitUrl = "/api/student/info-form/submit";
    private int _mehmetId;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        await using var db = fixture.CreateContext();
        var bm = new Department { Code = "BM", Name = "Bilgisayar Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var a1 = TestData.Advisor("A1", bm);
        var mehmet = TestData.Student("220201034", bm);
        var zeynep = TestData.Student("220201112", bm);
        db.AddRange(a1, mehmet, zeynep);
        db.AdvisorAssignments.Add(TestData.Assignment(mehmet, a1));
        await db.SaveChangesAsync();
        _mehmetId = mehmet.Id;

        await TestUsers.CreateAsync(fixture.Factory, "a1", Roles.Advisor, advisorId: a1.Id);
        await TestUsers.CreateAsync(fixture.Factory, "mehmet", Roles.Student, studentId: mehmet.Id);
        await TestUsers.CreateAsync(fixture.Factory, "zeynep", Roles.Student, studentId: zeynep.Id);
        await TestUsers.CreateAsync(fixture.Factory, "bolum.admin", Roles.DepartmentAdmin, departmentId: bm.Id);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Student_adds_kyk_and_institution_scholarships_as_separate_rows()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");

        var kyk = await AddAsync(client, new ScholarshipRequest(ScholarshipType.KykLoan, "yok sayılır", 3000m, false));
        var vakif = await AddAsync(client, new ScholarshipRequest(ScholarshipType.Other, "  Türkiye Diyanet Vakfı ", 1500.5m, false));
        var belediye = await AddAsync(client, new ScholarshipRequest(ScholarshipType.Other, "Konya Büyükşehir Belediyesi", 1000m, true));

        Assert.Equal(new ScholarshipItem(kyk.Id, ScholarshipType.KykLoan, "KYK Öğrenim Kredisi", 3000m, IsRepayable: true), kyk);
        Assert.Equal("Türkiye Diyanet Vakfı", vakif.Name);
        Assert.False(vakif.IsRepayable);
        Assert.True(belediye.IsRepayable);

        var form = (await client.GetFromJsonAsync<InfoFormResponse>(FormUrl, TestUsers.Json))!;
        Assert.Null(form.Fields);                                  // form doldurulmamış olsa da satırlar döner
        Assert.Equal(3, form.Scholarships.Count);
        Assert.Equal(1500.5m, form.Scholarships.Single(s => s.Id == vakif.Id).MonthlyAmount);
    }

    [Theory]
    [InlineData(ScholarshipType.KykScholarship, ScholarshipType.KykLoan)]
    [InlineData(ScholarshipType.KykLoan, ScholarshipType.KykScholarship)]
    [InlineData(ScholarshipType.KykScholarship, ScholarshipType.KykScholarship)]
    public async Task Kyk_scholarship_and_kyk_loan_cannot_be_chosen_together(ScholarshipType first, ScholarshipType second)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");
        await AddAsync(client, new ScholarshipRequest(first, null, 3000m, null));

        var response = await client.PostAsJsonAsync(Url, new ScholarshipRequest(second, null, 3000m, null), TestUsers.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("KYK Bursu ve KYK Öğrenim Kredisi aynı anda seçilemez.", (await ErrorsAsync(response))["type"]);
    }

    [Fact]
    public async Task Database_also_rejects_a_second_kyk_row()
    {
        await using var db = fixture.CreateContext();
        db.StudentScholarships.Add(new StudentScholarship { StudentId = _mehmetId, Type = ScholarshipType.KykScholarship, MonthlyAmount = 1, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        db.StudentScholarships.Add(new StudentScholarship { StudentId = _mehmetId, Type = ScholarshipType.KykLoan, MonthlyAmount = 1, CreatedAt = DateTime.UtcNow });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Institution_rows_need_a_name_type_and_positive_amount()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");

        var response = await client.PostAsJsonAsync(Url, new ScholarshipRequest(ScholarshipType.Other, "  ", 0m, null), TestUsers.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["institutionName", "isRepayable", "monthlyAmount"], (await ErrorsAsync(response)).Keys.Order());
    }

    [Fact]
    public async Task At_most_ten_rows_can_be_added()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");
        for (var i = 1; i <= ScholarshipRules.MaxRows; i++)
        {
            await AddAsync(client, new ScholarshipRequest(ScholarshipType.Other, $"Vakıf {i}", 100m, false));
        }

        var response = await client.PostAsJsonAsync(Url, new ScholarshipRequest(ScholarshipType.Other, "Vakıf 11", 100m, false), TestUsers.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Saving_the_form_again_never_removes_scholarship_rows()
    {
        // Hocanın maddesi: öğrenci formu tekrar kaydettiğinde daha önce girdiği burs satırları kaybolmamalı
        var client = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");
        await AddAsync(client, new ScholarshipRequest(ScholarshipType.KykScholarship, null, 3000m, null));
        await AddAsync(client, new ScholarshipRequest(ScholarshipType.Other, "Vakıf", 1000m, false));
        var fields = InfoFormsApiTests.ValidFields() with { ReceivesScholarship = true };

        for (var i = 0; i < 3; i++)
        {
            var response = await client.PostAsJsonAsync(SubmitUrl, new InfoFormRequest(fields with { HouseholdSize = 3 + i }, true), TestUsers.Json);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var form = (await response.Content.ReadFromJsonAsync<InfoFormResponse>(TestUsers.Json))!;
            Assert.Equal(2, form.Scholarships.Count);
        }
        await using var db = fixture.CreateContext();
        Assert.Equal(2, await db.StudentScholarships.CountAsync());
    }

    [Fact]
    public async Task Receives_scholarship_answer_must_match_the_rows()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");

        var yesWithoutRows = await client.PostAsJsonAsync(SubmitUrl,
            new InfoFormRequest(InfoFormsApiTests.ValidFields() with { ReceivesScholarship = true }, true), TestUsers.Json);
        Assert.Equal(HttpStatusCode.BadRequest, yesWithoutRows.StatusCode);
        Assert.Equal("Aldığınız burs ve kredileri aşağıdaki listeye ekleyin.", (await ErrorsAsync(yesWithoutRows))["receivesScholarship"]);

        await AddAsync(client, new ScholarshipRequest(ScholarshipType.KykLoan, null, 3000m, null));
        var noWithRows = await client.PostAsJsonAsync(SubmitUrl,
            new InfoFormRequest(InfoFormsApiTests.ValidFields() with { ReceivesScholarship = false }, true), TestUsers.Json);
        Assert.Equal(HttpStatusCode.BadRequest, noWithRows.StatusCode);
        Assert.Contains("receivesScholarship", (await ErrorsAsync(noWithRows)).Keys);
    }

    [Fact]
    public async Task Student_deletes_own_row_but_not_someone_elses()
    {
        var mehmet = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");
        var zeynep = await TestUsers.ClientForAsync(fixture.Factory, "zeynep");
        var row = await AddAsync(mehmet, new ScholarshipRequest(ScholarshipType.Other, "Vakıf", 1000m, false));

        Assert.Equal(HttpStatusCode.NotFound, (await zeynep.DeleteAsync($"{Url}/{row.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await mehmet.DeleteAsync($"{Url}/{row.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await mehmet.DeleteAsync($"{Url}/{row.Id}")).StatusCode);
        await using var db = fixture.CreateContext();
        Assert.False(await db.StudentScholarships.AnyAsync());
    }

    [Theory]
    [InlineData("a1")]
    [InlineData("bolum.admin")]
    public async Task Advisor_and_department_admin_see_rows_but_cannot_change_them(string user)
    {
        var row = await AddAsync(await TestUsers.ClientForAsync(fixture.Factory, "mehmet"),
            new ScholarshipRequest(ScholarshipType.KykScholarship, null, 3000m, null));
        var client = await TestUsers.ClientForAsync(fixture.Factory, user);

        var form = (await client.GetFromJsonAsync<InfoFormResponse>($"/api/students/{_mehmetId}/info-form", TestUsers.Json))!;
        Assert.Equal("KYK Bursu", Assert.Single(form.Scholarships).Name);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PostAsJsonAsync(Url, new ScholarshipRequest(ScholarshipType.KykLoan, null, 1m, null), TestUsers.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync($"{Url}/{row.Id}")).StatusCode);
    }

    [Fact]
    public async Task Rows_are_audited_without_institution_names_or_amounts()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");
        var row = await AddAsync(client, new ScholarshipRequest(ScholarshipType.Other, "GİZLİ-VAKIF", 4321m, false));
        await client.DeleteAsync($"{Url}/{row.Id}");

        await using var db = fixture.CreateContext();
        var logs = await db.AuditLogs.Where(l => l.EntityType == nameof(StudentScholarship)).ToListAsync();
        Assert.Equal([AuditActions.Created, AuditActions.Deleted], logs.OrderBy(l => l.Id).Select(l => l.Action));
        Assert.DoesNotContain(logs, l => l.Details!.Contains("GİZLİ-VAKIF") || l.Details.Contains("4321"));
        Assert.Contains($"\"StudentId\":{_mehmetId}", logs[0].Details);   // hangi öğrencinin satırı olduğu görünür
    }

    private static async Task<ScholarshipItem> AddAsync(HttpClient client, ScholarshipRequest request)
    {
        var response = await client.PostAsJsonAsync(Url, request, TestUsers.Json);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ScholarshipItem>(TestUsers.Json))!;
    }

    private static async Task<Dictionary<string, string>> ErrorsAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("errors").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!);
    }
}
