using System.Net;
using System.Net.Http.Json;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.InfoForms;
using OgrenciDanismanlik.Application.Scholarships;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Export;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>Kolay filtreleme ve Excel'e aktarma (5.8): bilgi formu, burs ve puan filtreleri; Excel = ekrandaki liste.</summary>
[Collection(DatabaseCollection.Name)]
public class StudentFiltersApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private Seed _seed = null!;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        _seed = await SeedAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [InlineData("martyrOrVeteranRelative=true", new[] { "Ali" })]
    [InlineData("birthProvinceCode=6", new[] { "Ali", "Veli" })]
    [InlineData("familyProvinceCode=42", new[] { "Ali" })]
    [InlineData("reportedDisability=true", new[] { "Veli" })]
    [InlineData("unreportedHealthIssue=true", new[] { "Ayşe" })]
    [InlineData("bloodType=AbPositive", new[] { "Ayşe" })]
    [InlineData("formStatus=Submitted", new[] { "Ali", "Ayşe", "Veli" })]
    [InlineData("formStatus=Draft", new[] { "Deniz" })]
    [InlineData("formStatus=NotStarted", new[] { "Can" })]
    [InlineData("scholarship=any", new[] { "Ali", "Ayşe" })]
    [InlineData("scholarship=kyk", new[] { "Ali" })]
    [InlineData("scholarship=none", new[] { "Veli" })]         // formu olmayan Can'ın ve taslaktaki Deniz'in burs durumu bilinmez
    [InlineData("gpaMin=3.5", new[] { "Ayşe" })]
    [InlineData("birthProvinceCode=6&reportedDisability=false", new[] { "Ali" })]   // birlikte kullanılır
    public async Task Form_and_scholarship_filters_can_be_combined(string filter, string[] expected)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");

        Assert.Equal(expected, await FirstNamesAsync(client, filter));
    }

    [Fact]
    public async Task Department_admin_filters_by_advisor()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");

        Assert.Equal(["Ayşe", "Can", "Deniz"], await FirstNamesAsync(client, $"advisorId={_seed.A2.Id}"));
    }

    [Fact]
    public async Task Advisor_filters_only_within_own_students()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "a1");

        Assert.Equal(["Ali", "Veli"], await FirstNamesAsync(client, "formStatus=Submitted"));
        Assert.Empty(await FirstNamesAsync(client, "bloodType=AbPositive"));   // Ayşe A2'nin öğrencisi
    }

    [Fact]
    public async Task Score_filters_use_the_same_calculation_as_the_detail()
    {
        await SetMinimumWageAsync();
        var client = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");

        var all = await ListAsync(client, "formStatus=Submitted");
        var details = new Dictionary<string, int?>();
        foreach (var item in all.Items)
        {
            var score = (await client.GetFromJsonAsync<ScholarshipScore>($"/api/students/{item.Id}/scholarship-score", TestUsers.Json))!;
            details[item.FirstName] = score.Total;
            Assert.Equal(score.Total, item.ScholarshipScore);                 // listedeki puan = detaydaki puan
            Assert.Equal(score.NeedsMealScholarship, item.NeedsMealScholarship);
        }

        var min = details.Values.Max()!.Value;
        Assert.Equal(details.Where(d => d.Value >= min).Select(d => d.Key).Order(), await FirstNamesAsync(client, $"scoreMin={min}"));
        var needy = all.Items.Where(i => i.NeedsMealScholarship == true).Select(i => i.FirstName).Order().ToList();
        Assert.NotEmpty(needy);
        Assert.Equal(needy, await FirstNamesAsync(client, "needsMealScholarship=true"));
        // Puanı hesaplanamayan (formu olmayan ya da taslakta) öğrenci hiçbir puan filtresine girmez
        Assert.DoesNotContain("Can", await FirstNamesAsync(client, "needsMealScholarship=false"));
        Assert.DoesNotContain("Deniz", await FirstNamesAsync(client, "needsMealScholarship=false"));
        var deniz = (await ListAsync(client, "formStatus=Draft")).Items.Single();
        Assert.Null((await client.GetFromJsonAsync<ScholarshipScore>($"/api/students/{deniz.Id}/scholarship-score", TestUsers.Json))!.Total);
    }

    [Fact]
    public async Task List_items_show_form_status_for_advisors()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");

        var items = (await ListAsync(client, "")).Items.ToDictionary(i => i.FirstName);

        Assert.Equal(InfoFormStatus.Submitted, items["Ali"].FormStatus);
        Assert.Equal(InfoFormStatus.NotStarted, items["Can"].FormStatus);
        Assert.Equal(0, items["Can"].FormPercent);
        Assert.Equal(InfoFormStatus.Draft, items["Deniz"].FormStatus);
        Assert.InRange(items["Deniz"].FormPercent!.Value, 1, 99);
        // Testteki formlar tüm zorunlu alanları içermez: gönderilmiş eski bir form da %100'ün altında görünebilir
        Assert.InRange(items["Ali"].FormPercent!.Value, 1, 99);
        Assert.True(items["Ali"].FormPercent > items["Deniz"].FormPercent);   // Ali'nin cep telefonu da dolu
        Assert.Null(items["Ali"].ScholarshipScore);                           // asgari ücret girilmedi
    }

    [Theory]
    [InlineData("bloodType=Purple")]
    [InlineData("birthProvinceCode=82")]
    [InlineData("scholarship=bazen")]
    [InlineData("scoreMin=101")]
    public async Task Invalid_filter_values_return_400(string filter)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");

        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"/api/students?{filter}")).StatusCode);
    }

    [Fact]
    public async Task Students_cannot_use_counseling_filters()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "ali");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/students?bloodType=AbPositive")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/students")).StatusCode);
    }

    [Fact]
    public async Task Excel_has_exactly_the_rows_of_the_filtered_list_in_the_same_order()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");
        const string filter = "birthProvinceCode=6&sort=number";

        var list = await ListAsync(client, filter + "&pageSize=1");      // sayfalama Excel'i etkilemez
        var response = await client.GetAsync($"/api/students/export?{filter}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", response.Content.Headers.ContentType!.MediaType);
        Assert.EndsWith(".xlsx", response.Content.Headers.ContentDisposition!.FileNameStar ?? response.Content.Headers.ContentDisposition.FileName);
        using var workbook = new XLWorkbook(await response.Content.ReadAsStreamAsync());
        var sheet = workbook.Worksheet("Öğrenciler");
        Assert.Equal(StudentListExcelWriter.Headers, sheet.Row(1).Cells(1, StudentListExcelWriter.Headers.Length).Select(c => c.GetString()));
        var numbers = sheet.RowsUsed().Skip(1).Select(r => r.Cell(1).GetString()).ToList();
        Assert.Equal(list.TotalCount, numbers.Count);
        Assert.Equal(["220201001", "220201004"], numbers);

        var ali = sheet.RowsUsed().Skip(1).First();
        Assert.Equal("Ali Test", ali.Cell(2).GetString());
        Assert.Equal("Gönderildi", ali.Cell(11).GetString());               // form durumu (8.2)
        Assert.Equal(ali.Cell(12).GetValue<int>(), list.Items[0].FormPercent);
        Assert.Equal("Ankara", ali.Cell(13).GetString());
        Assert.Equal("Konya", ali.Cell(14).GetString());
        Assert.Equal("Evet", ali.Cell(16).GetString());                      // şehit/gazi yakını
        Assert.Equal("KYK Öğrenim Kredisi; Vakıf", ali.Cell(20).GetString());
    }

    [Fact]
    public async Task Excel_has_no_phone_address_or_health_descriptions()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");

        var bytes = await client.GetByteArrayAsync("/api/students/export");

        using var workbook = new XLWorkbook(new MemoryStream(bytes));
        var text = string.Join("|", workbook.Worksheet("Öğrenciler").CellsUsed().Select(c => c.GetString()));
        Assert.DoesNotContain("0532", text);
        Assert.DoesNotContain("GİZLİ-ADRES", text);
        Assert.DoesNotContain("10000000146", text);      // TC kimlik no Excel'e girmez (6.1)
        Assert.DoesNotContain("GİZLİ-SAĞLIK", text);
    }

    [Fact]
    public async Task Export_is_audited_with_filters_and_row_count()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "a1");

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/students/export?formStatus=Submitted")).StatusCode);

        await using var db = fixture.CreateContext();
        var log = await db.AuditLogs.SingleAsync(l => l.Action == AuditActions.StudentListExported);
        Assert.Equal("2 satır; filtreler: form=Submitted", log.Details);
    }

    [Theory]
    [InlineData("ali")]
    [InlineData("sistem.admin")]
    public async Task Students_and_system_admin_cannot_export(string user)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, user);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/students/export")).StatusCode);
    }

    private static async Task<PagedResult<StudentListItem>> ListAsync(HttpClient client, string filter)
    {
        var response = await client.GetAsync($"/api/students?pageSize=100&{filter}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PagedResult<StudentListItem>>(TestUsers.Json))!;
    }

    private static async Task<List<string>> FirstNamesAsync(HttpClient client, string filter) =>
        (await ListAsync(client, filter)).Items.Select(i => i.FirstName).Order().ToList();

    private async Task SetMinimumWageAsync()
    {
        var admin = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");
        var response = await admin.PutAsJsonAsync("/api/settings/scholarship-scoring",
            ScholarshipScoringConfig.Defaults with { NetMinimumWage = 22_000m }, TestUsers.Json);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private sealed record Seed(Advisor A1, Advisor A2);

    /// <summary>
    /// BM bölümü. A1: Ali (Ankara doğumlu, ailesi Konya'da, şehit/gazi yakını, KYK kredisi + vakıf bursu) ve
    /// Veli (Ankara doğumlu, raporlu engel, burs yok). A2: Ayşe (AB Rh+, raporsuz sağlık sorunu, GANO 3,60, vakıf bursu)
    /// Can (formu yok) ve Deniz (taslak: Ankara doğumlu, şehit/gazi yakını, ama henüz göndermedi; 8.2).
    /// </summary>
    private async Task<Seed> SeedAsync()
    {
        await using var db = fixture.CreateContext();
        var bm = new Department { Code = "BM", Name = "Bilgisayar Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var a1 = TestData.Advisor("A1", bm);
        var a2 = TestData.Advisor("A2", bm);
        Student Make(string number, string firstName, decimal gpa)
        {
            var s = TestData.Student(number, bm);
            s.FirstName = firstName;
            s.LastName = "Test";
            s.Gpa = gpa;
            return s;
        }
        var ali = Make("220201001", "Ali", 2.10m);
        var ayse = Make("220201002", "Ayşe", 3.60m);
        var can = Make("220201003", "Can", 2.80m);
        var veli = Make("220201004", "Veli", 2.40m);
        var deniz = Make("220201005", "Deniz", 2.50m);
        db.AddRange(a1, a2, ali, ayse, can, veli, deniz);
        db.AdvisorAssignments.AddRange(
            TestData.Assignment(ali, a1), TestData.Assignment(veli, a1),
            TestData.Assignment(ayse, a2), TestData.Assignment(can, a2), TestData.Assignment(deniz, a2));
        await db.SaveChangesAsync();

        db.StudentInfoForms.AddRange(
            Form(ali.Id, birth: 6, family: 42, martyr: true, mobile: "0532 111 11 11"),
            Form(ayse.Id, birth: 34, family: 34, blood: BloodType.AbPositive, unreported: true),
            Form(veli.Id, birth: 6, family: 6, reported: true),
            Draft(Form(deniz.Id, birth: 6, family: 42, martyr: true)));
        db.StudentScholarships.AddRange(
            new StudentScholarship { StudentId = ali.Id, Type = ScholarshipType.KykLoan, MonthlyAmount = 3000, IsRepayable = true, CreatedAt = DateTime.UtcNow },
            new StudentScholarship { StudentId = ali.Id, Type = ScholarshipType.Other, InstitutionName = "Vakıf", MonthlyAmount = 1000, CreatedAt = DateTime.UtcNow },
            new StudentScholarship { StudentId = ayse.Id, Type = ScholarshipType.Other, InstitutionName = "Vakıf", MonthlyAmount = 1000, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        await TestUsers.CreateAsync(fixture.Factory, "a1", Roles.Advisor, advisorId: a1.Id);
        await TestUsers.CreateAsync(fixture.Factory, "ali", Roles.Student, studentId: ali.Id);
        await TestUsers.CreateAsync(fixture.Factory, "bolum.admin", Roles.DepartmentAdmin, departmentId: bm.Id);
        await TestUsers.CreateAsync(fixture.Factory, "sistem.admin", Roles.SystemAdmin);
        return new Seed(a1, a2);
    }

    private static StudentInfoForm Draft(StudentInfoForm form)
    {
        form.SubmittedAt = null;
        return form;
    }

    private static StudentInfoForm Form(int studentId, int birth, int family, bool martyr = false, BloodType? blood = null,
        bool reported = false, bool unreported = false, string? mobile = null) => new()
    {
        StudentId = studentId,
        BirthProvinceCode = birth,
        FamilyProvinceCode = family,
        IsMartyrOrVeteranRelative = martyr,
        BloodType = blood,
        HasReportedDisability = reported,
        DisabilityPercentage = reported ? 40 : null,
        HasUnreportedHealthIssue = unreported,
        UnreportedHealthIssueDescription = unreported ? "GİZLİ-SAĞLIK" : null,
        MobilePhone = mobile,
        FamilyAddress = "GİZLİ-ADRES",
        NationalId = "10000000146",
        Housing = StudentHousing.KykDormitory,
        MotherIsAlive = true,
        FatherIsAlive = true,
        ParentsRelationship = ParentsRelationship.Together,
        HouseholdSize = 4,
        HouseholdMonthlyIncome = 20_000m,
        FamilyHome = FamilyHome.Rented,
        Employment = StudentEmployment.None,
        SubmittedAt = DateTime.UtcNow
    };
}
