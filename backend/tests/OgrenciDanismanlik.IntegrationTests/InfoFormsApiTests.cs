using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.InfoForms;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Auditing;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>Öğrenci bilgi formu API'si ve yetki kuralları (5.4).</summary>
[Collection(DatabaseCollection.Name)]
public class InfoFormsApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string MyFormUrl = "/api/student/info-form";
    private const string SecretText = "GİZLİ-SAĞLIK-BİLGİSİ";
    private Seed _seed = null!;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        _seed = await SeedAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Student_sees_empty_form_before_filling_it()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");

        var form = (await client.GetFromJsonAsync<InfoFormResponse>(MyFormUrl, TestUsers.Json))!;

        Assert.Equal(_seed.Mehmet.Id, form.StudentId);
        Assert.Null(form.Fields);
        Assert.Null(form.SubmittedAt);
        Assert.True(form.CanEdit);
    }

    [Fact]
    public async Task Student_fills_form_and_reads_it_back_with_cleaned_values()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");

        var response = await client.PutAsJsonAsync(MyFormUrl, new InfoFormRequest(ValidFields() with
        {
            HighSchool = "  Konya Anadolu Lisesi  ",
            Hobbies = "   ",
            // Engel yokken gönderilen oran ve açıklama kaydedilmez
            HasReportedDisability = false,
            DisabilityPercentage = 50,
            DisabilityDescription = "yok sayılır",
            // Vefat eden babanın telefonu/geliri tutulmaz; ikisi hayatta olmadığı için birliktelik de boş kalır
            Father = new ParentInfo("Ali Yılmaz", false, 2020, "0532 111 22 33", EducationLevel.HighSchool,
                EmploymentStatus.Working, "Çiftçi", 20000m),
            ParentsRelationship = ParentsRelationship.Together,
            Employment = StudentEmployment.None,
            StudentMonthlyIncome = 5000m
        }, DeclarationAccepted: true), TestUsers.Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = (await client.GetFromJsonAsync<InfoFormResponse>(MyFormUrl, TestUsers.Json))!;
        var f = saved.Fields!;
        Assert.Equal("Konya Anadolu Lisesi", f.HighSchool);
        Assert.Null(f.Hobbies);
        Assert.Null(f.DisabilityPercentage);
        Assert.Null(f.DisabilityDescription);
        Assert.False(f.Father!.IsAlive);
        Assert.Equal(2020, f.Father.DeathYear);
        Assert.Null(f.Father.Phone);
        Assert.Null(f.Father.MonthlyIncome);
        Assert.Equal(EducationLevel.HighSchool, f.Father.Education);   // öğrenim durumu vefat edende de tutulur
        Assert.Null(f.ParentsRelationship);
        Assert.Null(f.StudentMonthlyIncome);
        Assert.Equal(42, f.BirthProvinceCode);
        Assert.Equal("Konya", saved.BirthProvinceName);
        Assert.Equal("Ankara", saved.FamilyProvinceName);
        Assert.Equal(25000m, f.HouseholdMonthlyIncome);                  // gelir tutarı (3,2) hassasiyete kırpılmaz
        Assert.Equal(BloodType.AbPositive, f.BloodType);
        Assert.NotNull(saved.SubmittedAt);
        Assert.Null(saved.UpdatedAt);
    }

    [Fact]
    public async Task Saving_again_updates_the_same_form_and_keeps_first_submission_time()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");
        await SaveAsync(client, ValidFields());
        var first = (await client.GetFromJsonAsync<InfoFormResponse>(MyFormUrl, TestUsers.Json))!;

        var response = await client.PutAsJsonAsync(MyFormUrl,
            new InfoFormRequest(ValidFields() with { HouseholdSize = 6 }, true), TestUsers.Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var second = (await response.Content.ReadFromJsonAsync<InfoFormResponse>(TestUsers.Json))!;
        Assert.Equal(6, second.Fields!.HouseholdSize);
        Assert.Equal(first.SubmittedAt, second.SubmittedAt);
        Assert.NotNull(second.UpdatedAt);
        await using var db = fixture.CreateContext();
        Assert.Equal(1, await db.StudentInfoForms.CountAsync());
    }

    [Fact]
    public async Task Empty_form_returns_turkish_errors_for_every_required_field()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");

        var response = await client.PutAsJsonAsync(MyFormUrl, new InfoFormRequest(EmptyFields(), false), TestUsers.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await ErrorsAsync(response);
        string[] required =
        [
            "housing", "hasReportedDisability", "hasUnreportedHealthIssue", "hasChronicCondition",
            "isMartyrOrVeteranRelative", "grewUpInStateCare", "isNationalAthlete", "isDisasterVictim",
            "mother.isAlive", "father.isAlive", "householdSize", "householdMonthlyIncome", "familyHome",
            "hasDisabledOrDependentFamilyMember", "siblingCount", "siblingsInUniversity", "siblingsInHighSchool",
            "siblingsInPrimarySchool", "employment", "receivesScholarship", "declarationAccepted"
        ];
        Assert.Equal(required.Order(), errors.Keys.Order());
        Assert.Equal("Hanedeki kişi sayısı zorunludur.", errors["householdSize"]);
        await using var db = fixture.CreateContext();
        Assert.False(await db.StudentInfoForms.AnyAsync());
    }

    [Fact]
    public async Task Dependent_rules_are_checked_on_the_server()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");

        var response = await client.PutAsJsonAsync(MyFormUrl, new InfoFormRequest(ValidFields() with
        {
            HasReportedDisability = true,
            DisabilityPercentage = null,
            ParentsRelationship = null,                 // ikisi de hayattayken zorunlu
            SiblingCount = 1,
            SiblingsInUniversity = 1,
            SiblingsInHighSchool = 1,
            BirthProvinceCode = 82,
            BirthDate = TestClock.Today.AddDays(1),
            MobilePhone = "abc",
            PersonalEmail = "gecersiz",
            HouseholdMonthlyIncome = -1
        }, true), TestUsers.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await ErrorsAsync(response);
        Assert.Equal(
            ["birthDate", "birthProvinceCode", "disabilityPercentage", "householdMonthlyIncome", "mobilePhone",
             "parentsRelationship", "personalEmail", "siblingCount"],
            errors.Keys.Order());
    }

    [Fact]
    public async Task Advisor_reads_own_students_form_read_only_and_view_is_audited()
    {
        await SaveAsync(await TestUsers.ClientForAsync(fixture.Factory, "mehmet"), ValidFields());
        var client = await TestUsers.ClientForAsync(fixture.Factory, "a1");

        var form = (await client.GetFromJsonAsync<InfoFormResponse>(StudentFormUrl(_seed.Mehmet), TestUsers.Json))!;

        Assert.False(form.CanEdit);
        Assert.Equal(4, form.Fields!.HouseholdSize);
        await using var db = fixture.CreateContext();
        Assert.True(await db.AuditLogs.AnyAsync(l => l.Action == AuditActions.StudentViewed
            && l.Details == "Bilgi formu" && l.EntityId == _seed.Mehmet.Id.ToString()));
    }

    [Fact]
    public async Task Advisor_sees_empty_form_when_student_has_not_filled_it()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "a1");

        var form = (await client.GetFromJsonAsync<InfoFormResponse>(StudentFormUrl(_seed.Mehmet), TestUsers.Json))!;

        Assert.Null(form.Fields);
        Assert.False(form.CanEdit);
    }

    [Fact]
    public async Task Advisor_cannot_read_other_advisors_student_and_unknown_student_is_not_found()
    {
        await SaveAsync(await TestUsers.ClientForAsync(fixture.Factory, "zeynep"), ValidFields());
        var client = await TestUsers.ClientForAsync(fixture.Factory, "a1");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(StudentFormUrl(_seed.Zeynep))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/students/999999/info-form")).StatusCode);
        await using var db = fixture.CreateContext();
        Assert.True(await db.AuditLogs.AnyAsync(l => l.Action == AuditActions.StudentAccessDenied
            && l.EntityId == _seed.Zeynep.Id.ToString()));
    }

    [Fact]
    public async Task Department_admin_reads_forms_of_own_department_but_cannot_write()
    {
        await SaveAsync(await TestUsers.ClientForAsync(fixture.Factory, "zeynep"), ValidFields());
        var client = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");

        var form = (await client.GetFromJsonAsync<InfoFormResponse>(StudentFormUrl(_seed.Zeynep), TestUsers.Json))!;
        Assert.False(form.CanEdit);
        Assert.NotNull(form.Fields);

        var write = await client.PutAsJsonAsync(MyFormUrl, new InfoFormRequest(ValidFields(), true), TestUsers.Json);
        Assert.Equal(HttpStatusCode.Forbidden, write.StatusCode);
    }

    [Fact]
    public async Task Department_admin_of_other_department_cannot_read_forms()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "ee.admin");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(StudentFormUrl(_seed.Mehmet))).StatusCode);
    }

    [Theory]
    [InlineData("sistem.admin")]
    [InlineData("a1")]
    public async Task Only_students_can_use_their_own_form_endpoints(string user)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, user);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(MyFormUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PutAsJsonAsync(MyFormUrl, new InfoFormRequest(ValidFields(), true), TestUsers.Json)).StatusCode);
    }

    [Theory]
    [InlineData("sistem.admin")]
    [InlineData("mehmet")]
    public async Task System_admin_and_students_cannot_open_forms_by_student_id(string user)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, user);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(StudentFormUrl(_seed.Mehmet))).StatusCode);
    }

    [Fact]
    public async Task Form_is_closed_until_the_kvkk_notice_is_accepted()
    {
        await TestUsers.CreateAsync(fixture.Factory, "elif", Roles.Student, kvkkAccepted: false, studentId: _seed.Elif.Id);
        var client = await TestUsers.ClientForAsync(fixture.Factory, "elif");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(MyFormUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PutAsJsonAsync(MyFormUrl, new InfoFormRequest(ValidFields(), true), TestUsers.Json)).StatusCode);
    }

    [Fact]
    public async Task Form_changes_are_audited_without_their_values()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");

        await SaveAsync(client, ValidFields() with { HasChronicCondition = true, ChronicConditionDescription = SecretText });
        await SaveAsync(client, ValidFields() with { HasChronicCondition = true, ChronicConditionDescription = SecretText + "-2" });

        await using var db = fixture.CreateContext();
        var created = await db.AuditLogs.SingleAsync(l => l.EntityType == nameof(StudentInfoForm) && l.Action == AuditActions.Created);
        Assert.Equal(_seed.Mehmet.Id.ToString(), created.EntityId);
        Assert.Contains($"\"ChronicConditionDescription\":\"{AuditSaveChangesInterceptor.MaskedValue}\"", created.Details);
        Assert.Contains($"\"HouseholdSize\":\"{AuditSaveChangesInterceptor.MaskedValue}\"", created.Details);
        var updated = await db.AuditLogs.SingleAsync(l => l.EntityType == nameof(StudentInfoForm) && l.Action == AuditActions.Updated);
        Assert.Contains("\"ChronicConditionDescription\":{\"Changed\":true}", updated.Details);
        Assert.False(await db.AuditLogs.AnyAsync(l => l.Details!.Contains(SecretText)));
        Assert.False(await db.AuditLogs.AnyAsync(l => l.Details!.Contains("Konya")));
    }

    [Fact]
    public async Task Province_list_has_81_provinces_by_plate_code()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");

        var provinces = (await client.GetFromJsonAsync<List<ProvinceItem>>("/api/reference/provinces", TestUsers.Json))!;

        Assert.Equal(81, provinces.Count);
        Assert.Equal(new ProvinceItem(6, "Ankara"), provinces[5]);
        Assert.Equal(new ProvinceItem(42, "Konya"), provinces[41]);
        Assert.Equal(new ProvinceItem(81, "Düzce"), provinces[80]);
    }

    /// <summary>Tüm zorunlu alanları dolu, geçerli bir form (Konya doğumlu, ailesi Ankara'da).</summary>
    internal static InfoFormFields ValidFields() => EmptyFields() with
    {
        BirthDate = new DateOnly(2003, 5, 10),
        BirthProvinceCode = 42,
        Gender = Gender.Male,
        BloodType = BloodType.AbPositive,
        MobilePhone = "0532 123 45 67",
        PersonalEmail = "mehmet@example.com",
        Housing = StudentHousing.KykDormitory,
        HasReportedDisability = false,
        HasUnreportedHealthIssue = false,
        HasChronicCondition = false,
        IsMartyrOrVeteranRelative = false,
        GrewUpInStateCare = false,
        IsNationalAthlete = false,
        IsDisasterVictim = false,
        Mother = new ParentInfo("Ayşe Yılmaz", true, null, null, EducationLevel.Primary, EmploymentStatus.NotWorking, null, null),
        Father = new ParentInfo("Ali Yılmaz", true, null, null, EducationLevel.HighSchool, EmploymentStatus.Working, "Memur", 25000m),
        ParentsRelationship = ParentsRelationship.Together,
        FamilyProvinceCode = 6,
        HouseholdSize = 4,
        HouseholdMonthlyIncome = 25000m,
        FamilyHome = FamilyHome.Rented,
        RealEstateCount = 0,
        VehicleCount = 1,
        HasDisabledOrDependentFamilyMember = false,
        SiblingCount = 2,
        SiblingsInUniversity = 1,
        SiblingsInHighSchool = 1,
        SiblingsInPrimarySchool = 0,
        Employment = StudentEmployment.None,
        ReceivesScholarship = false
    };

    internal static InfoFormFields EmptyFields() => new(
        null, null, null, null, null, null, null, null, null, null, null, null,
        null, null, null, null, null, null, null, null, null, null, null,
        null, null,
        null, null, null, null, null, null, null, null, null, null, null, null, null, null,
        null, null, null, null);

    private async Task SaveAsync(HttpClient client, InfoFormFields fields)
    {
        var response = await client.PutAsJsonAsync(MyFormUrl, new InfoFormRequest(fields, true), TestUsers.Json);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<Dictionary<string, string>> ErrorsAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("errors").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!);
    }

    private static string StudentFormUrl(Student student) => $"/api/students/{student.Id}/info-form";

    private sealed record Seed(Student Mehmet, Student Elif, Student Zeynep);

    /// <summary>BM bölümü: A1'in öğrencileri Mehmet ve Elif, A2'nin öğrencisi Zeynep; ayrıca EE bölümünün başkanı.</summary>
    private async Task<Seed> SeedAsync()
    {
        await using var db = fixture.CreateContext();
        var bm = new Department { Code = "BM", Name = "Bilgisayar Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var ee = new Department { Code = "EE", Name = "Elektrik-Elektronik Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var a1 = TestData.Advisor("A1", bm);
        var a2 = TestData.Advisor("A2", bm);
        var mehmet = TestData.Student("220201034", bm);
        var elif = TestData.Student("230201012", bm);
        var zeynep = TestData.Student("220201112", bm);
        db.AddRange(ee, a1, a2, mehmet, elif, zeynep);
        db.AdvisorAssignments.AddRange(TestData.Assignment(mehmet, a1), TestData.Assignment(elif, a1), TestData.Assignment(zeynep, a2));
        await db.SaveChangesAsync();

        await TestUsers.CreateAsync(fixture.Factory, "a1", Roles.Advisor, advisorId: a1.Id);
        await TestUsers.CreateAsync(fixture.Factory, "mehmet", Roles.Student, studentId: mehmet.Id);
        await TestUsers.CreateAsync(fixture.Factory, "zeynep", Roles.Student, studentId: zeynep.Id);
        await TestUsers.CreateAsync(fixture.Factory, "bolum.admin", Roles.DepartmentAdmin, departmentId: bm.Id);
        await TestUsers.CreateAsync(fixture.Factory, "ee.admin", Roles.DepartmentAdmin, departmentId: ee.Id);
        await TestUsers.CreateAsync(fixture.Factory, "sistem.admin", Roles.SystemAdmin);
        return new Seed(mehmet, elif, zeynep);
    }
}
