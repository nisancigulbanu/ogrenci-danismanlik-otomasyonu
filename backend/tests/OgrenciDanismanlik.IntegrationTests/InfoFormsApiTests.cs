using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.InfoForms;
using OgrenciDanismanlik.Application.Scholarships;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Auditing;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>Öğrenci bilgi formu API'si, PDF çıktısı ve yetki kuralları (5.4, 6.1).</summary>
[Collection(DatabaseCollection.Name)]
public class InfoFormsApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string MyFormUrl = "/api/student/info-form";
    private const string SubmitUrl = "/api/student/info-form/submit";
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

        var response = await client.PostAsJsonAsync(SubmitUrl, new InfoFormRequest(ValidFields() with
        {
            HighSchool = "  Konya Anadolu Lisesi  ",
            Nationality = "   ",
            // Engel yokken gönderilen oran ve açıklama kaydedilmez
            HasReportedDisability = false,
            DisabilityPercentage = 50,
            DisabilityDescription = "yok sayılır",
            // Vefat eden babanın telefonu/geliri tutulmaz; ikisi hayatta olmadığı için birliktelik de boş kalır
            Father = new ParentInfo("Ali Yılmaz", "0532 111 22 33", "Çiftçi", true, "Tarla", 20000m,
                EducationLevel.HighSchool, false, 2020),
            ParentsRelationship = ParentsRelationship.Together,
            Employment = StudentEmployment.None,
            StudentMonthlyIncome = 5000m
        }, DeclarationAccepted: true), TestUsers.Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = (await client.GetFromJsonAsync<InfoFormResponse>(MyFormUrl, TestUsers.Json))!;
        var f = saved.Fields!;
        Assert.Equal("Konya Anadolu Lisesi", f.HighSchool);
        Assert.Null(f.Nationality);
        Assert.Equal("10000000146", f.NationalId);
        Assert.Null(f.DisabilityPercentage);
        Assert.Null(f.DisabilityDescription);
        Assert.False(f.Father!.IsAlive);
        Assert.Equal(2020, f.Father.DeathYear);
        Assert.Null(f.Father.Phone);
        Assert.Null(f.Father.MonthlyIncome);
        Assert.Null(f.Father.HasSocialSecurity);
        Assert.Null(f.Father.Workplace);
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

        var response = await client.PostAsJsonAsync(SubmitUrl,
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

        var response = await client.PostAsJsonAsync(SubmitUrl, new InfoFormRequest(EmptyFields(), false), TestUsers.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await ErrorsAsync(response);
        string[] required =
        [
            "housing", "hasReportedDisability", "hasUnreportedHealthIssue", "hasChronicCondition",
            "isMartyrOrVeteranRelative", "grewUpInStateCare", "isNationalAthlete", "isDisasterVictim",
            "mother.isAlive", "father.isAlive", "householdSize", "householdMonthlyIncome", "familyHome",
            "hasDisabledFamilyMember", "siblingCount", "siblingsInUniversityInCity", "siblingsInUniversityOutOfCity",
            "siblingsInHighSchool", "siblingsInPrimarySchool", "employment", "receivesScholarship", "declarationAccepted",
            // 8.2'de zorunlu olanlar
            "mobilePhone", "personalEmail", "birthDate", "birthProvinceCode", "familyProvinceCode", "familyPhone",
            "realEstateCount", "vehicleCount"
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

        var response = await client.PostAsJsonAsync(SubmitUrl, new InfoFormRequest(ValidFields() with
        {
            HasReportedDisability = true,
            DisabilityPercentage = null,
            ParentsRelationship = null,                 // ikisi de hayattayken zorunlu
            SiblingCount = 1,
            SiblingsInUniversityInCity = 1,
            SiblingsInHighSchool = 1,
            BirthProvinceCode = 82,
            NationalId = "12345678951",
            Housing = StudentHousing.Other,             // "Diğer" açıklaması zorunlu
            HasDisabledFamilyMember = true,             // kim olduğu işaretlenmeli
            BirthDate = TestClock.Today.AddDays(1),
            MobilePhone = "abc",
            PersonalEmail = "gecersiz",
            HouseholdMonthlyIncome = -1
        }, true), TestUsers.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await ErrorsAsync(response);
        Assert.Equal(
            ["birthDate", "birthProvinceCode", "disabilityPercentage", "hasDisabledFamilyMember", "householdMonthlyIncome",
             "housingOtherDescription", "mobilePhone", "nationalId", "parentsRelationship", "personalEmail", "siblingCount"],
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

    // ---- 8.2: adım adım form, taslak ve gönderim ----

    [Fact]
    public async Task Draft_is_saved_with_empty_required_fields_and_reports_progress()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");

        var response = await client.PutAsJsonAsync(MyFormUrl, new InfoFormDraftRequest(EmptyFields() with
        {
            MobilePhone = "0532 123 45 67",
            PersonalEmail = "mehmet@example.com"
        }), TestUsers.Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var draft = (await response.Content.ReadFromJsonAsync<InfoFormResponse>(TestUsers.Json))!;
        Assert.Equal(InfoFormStatus.Draft, draft.Status);
        Assert.Null(draft.SubmittedAt);
        Assert.Equal(2, draft.Completion.Filled);
        Assert.Equal(InfoFormCompletion.UnconditionalCount, draft.Completion.Required);
        Assert.Equal(2 * 100 / InfoFormCompletion.UnconditionalCount, draft.Completion.Percent);
        Assert.Equal("birthDate", draft.Completion.Missing[0].Key);
        Assert.Equal(1, draft.Completion.Missing[0].Step);
        Assert.Null(draft.Fields!.HasReportedDisability);           // cevaplanmamış soru "hayır" sayılmaz
    }

    [Fact]
    public async Task Draft_checks_only_the_format_of_entered_values()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");

        var response = await client.PutAsJsonAsync(MyFormUrl, new InfoFormDraftRequest(EmptyFields() with
        {
            MobilePhone = "abc",
            NationalId = "12345678951"
        }), TestUsers.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(["mobilePhone", "nationalId"], (await ErrorsAsync(response)).Keys.Order());
    }

    [Fact]
    public async Task Incomplete_form_cannot_be_submitted()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");

        var response = await client.PostAsJsonAsync(SubmitUrl,
            new InfoFormRequest(ValidFields() with { VehicleCount = null }, true), TestUsers.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Araç sayısı zorunludur.", (await ErrorsAsync(response))["vehicleCount"]);
    }

    [Fact]
    public async Task Submitting_a_draft_marks_it_submitted_and_it_never_falls_back_to_draft()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync(MyFormUrl,
            new InfoFormDraftRequest(ValidFields() with { VehicleCount = null }), TestUsers.Json)).StatusCode);

        var submitted = await client.PostAsJsonAsync(SubmitUrl, new InfoFormRequest(ValidFields(), true), TestUsers.Json);
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        var form = (await submitted.Content.ReadFromJsonAsync<InfoFormResponse>(TestUsers.Json))!;
        Assert.Equal(InfoFormStatus.Submitted, form.Status);
        Assert.Equal(100, form.Completion.Percent);
        Assert.NotNull(form.SubmittedAt);

        // Gönderilmiş formda taslak ucu da zorunlu alanları ister
        var emptied = await client.PutAsJsonAsync(MyFormUrl,
            new InfoFormDraftRequest(ValidFields() with { VehicleCount = null }), TestUsers.Json);
        Assert.Equal(HttpStatusCode.BadRequest, emptied.StatusCode);
        Assert.Contains("vehicleCount", (await ErrorsAsync(emptied)).Keys);
        var after = (await client.GetFromJsonAsync<InfoFormResponse>(MyFormUrl, TestUsers.Json))!;
        Assert.Equal(InfoFormStatus.Submitted, after.Status);
        Assert.Equal(1, after.Fields!.VehicleCount);
    }

    [Fact]
    public async Task Advisor_sees_draft_progress_but_no_pdf_or_score_for_it()
    {
        var student = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");
        await student.PutAsJsonAsync(MyFormUrl, new InfoFormDraftRequest(ValidFields() with { VehicleCount = null }), TestUsers.Json);
        var client = await TestUsers.ClientForAsync(fixture.Factory, "a1");

        var form = (await client.GetFromJsonAsync<InfoFormResponse>(StudentFormUrl(_seed.Mehmet), TestUsers.Json))!;
        Assert.Equal(InfoFormStatus.Draft, form.Status);
        Assert.Equal(["vehicleCount"], form.Completion.Missing.Select(m => m.Key));
        Assert.Equal(1, form.Fields!.SiblingsInHighSchool);          // taslak değerleri salt okunur görünür

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(StudentPdfUrl(_seed.Mehmet))).StatusCode);
        var score = (await client.GetFromJsonAsync<ScholarshipScore>($"/api/students/{_seed.Mehmet.Id}/scholarship-score", TestUsers.Json))!;
        Assert.Null(score.Total);
    }

    [Fact]
    public async Task Department_admin_reads_forms_of_own_department_but_cannot_write()
    {
        await SaveAsync(await TestUsers.ClientForAsync(fixture.Factory, "zeynep"), ValidFields());
        var client = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");

        var form = (await client.GetFromJsonAsync<InfoFormResponse>(StudentFormUrl(_seed.Zeynep), TestUsers.Json))!;
        Assert.False(form.CanEdit);
        Assert.NotNull(form.Fields);

        var write = await client.PostAsJsonAsync(SubmitUrl, new InfoFormRequest(ValidFields(), true), TestUsers.Json);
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
            (await client.PostAsJsonAsync(SubmitUrl, new InfoFormRequest(ValidFields(), true), TestUsers.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PutAsJsonAsync(MyFormUrl, new InfoFormDraftRequest(ValidFields()), TestUsers.Json)).StatusCode);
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
            (await client.PostAsJsonAsync(SubmitUrl, new InfoFormRequest(ValidFields(), true), TestUsers.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PutAsJsonAsync(MyFormUrl, new InfoFormDraftRequest(ValidFields()), TestUsers.Json)).StatusCode);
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
        Assert.False(await db.AuditLogs.AnyAsync(l => l.Details!.Contains("10000000146")));
    }

    [Fact]
    public async Task Advisor_downloads_pdf_of_own_student_and_download_is_audited()
    {
        await SaveAsync(await TestUsers.ClientForAsync(fixture.Factory, "mehmet"), ValidFields());
        var client = await TestUsers.ClientForAsync(fixture.Factory, "a1");

        var response = await client.GetAsync(StudentPdfUrl(_seed.Mehmet));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal($"ogrenci-bilgi-formu-{_seed.Mehmet.StudentNumber}.pdf", response.Content.Headers.ContentDisposition!.FileName);
        Assert.Contains("no-store", response.Headers.CacheControl!.ToString());
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
        await using var db = fixture.CreateContext();
        var log = await db.AuditLogs.SingleAsync(l => l.Action == AuditActions.InfoFormPdfExported);
        Assert.Equal(_seed.Mehmet.Id.ToString(), log.EntityId);
        Assert.Equal("Bilgi formu PDF", log.Details);
    }

    [Fact]
    public async Task Student_downloads_own_pdf_and_department_admin_downloads_pdf_in_own_department()
    {
        await SaveAsync(await TestUsers.ClientForAsync(fixture.Factory, "zeynep"), ValidFields());

        var own = await (await TestUsers.ClientForAsync(fixture.Factory, "zeynep")).GetAsync(MyFormUrl + "/pdf");
        var admin = await (await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin")).GetAsync(StudentPdfUrl(_seed.Zeynep));

        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.Equal("application/pdf", own.Content.Headers.ContentType!.MediaType);
        Assert.Equal(HttpStatusCode.OK, admin.StatusCode);
    }

    [Fact]
    public async Task Pdf_is_not_found_until_the_form_is_filled()
    {
        var advisor = await TestUsers.ClientForAsync(fixture.Factory, "a1");
        var student = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");

        Assert.Equal(HttpStatusCode.NotFound, (await advisor.GetAsync(StudentPdfUrl(_seed.Mehmet))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await student.GetAsync(MyFormUrl + "/pdf")).StatusCode);
    }

    [Theory]
    [InlineData("a1")]            // başka danışmanın öğrencisi
    [InlineData("ee.admin")]      // başka bölümün başkanı
    [InlineData("sistem.admin")]
    [InlineData("mehmet")]        // başka öğrenci
    public async Task Pdf_of_another_users_student_is_forbidden(string user)
    {
        await SaveAsync(await TestUsers.ClientForAsync(fixture.Factory, "zeynep"), ValidFields());
        var client = await TestUsers.ClientForAsync(fixture.Factory, user);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(StudentPdfUrl(_seed.Zeynep))).StatusCode);
        await using var db = fixture.CreateContext();
        Assert.False(await db.AuditLogs.AnyAsync(l => l.Action == AuditActions.InfoFormPdfExported));
    }

    [Fact]
    public async Task Pdf_rows_are_derived_from_scholarships_and_work()
    {
        var student = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");
        Assert.Equal(HttpStatusCode.Created, (await student.PostAsJsonAsync("/api/student/scholarships",
            new ScholarshipRequest(ScholarshipType.KykLoan, null, 3000m, null), TestUsers.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await student.PostAsJsonAsync("/api/student/scholarships",
            new ScholarshipRequest(ScholarshipType.Other, "Vakıf", 1500m, false), TestUsers.Json)).StatusCode);
        await SaveAsync(student, ValidFields() with { ReceivesScholarship = true, Employment = StudentEmployment.PartTime, StudentMonthlyIncome = 6000m });
        // PDF yazıcısı araya girilen sahte yazıcıyla değiştirilir: servisin yazıcıya verdiği veri doğrudan denetlenir
        var capture = new CapturingPdfWriter();
        await using var factory = fixture.Factory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(services => services.AddSingleton<IInfoFormPdfWriter>(capture)));
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = student.DefaultRequestHeaders.Authorization;

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(MyFormUrl + "/pdf")).StatusCode);

        var data = capture.Last!;
        Assert.Equal(1500m, data.GrantMonthlyTotal);     // karşılıksız burslar
        Assert.Equal(3000m, data.LoanMonthlyTotal);      // geri ödemeli krediler
        Assert.Equal(6000m, data.Fields.StudentMonthlyIncome);
        Assert.Equal(_seed.Mehmet.StudentNumber, data.StudentNumber);
        Assert.Equal("Mühendislik Fakültesi", data.FacultyName);
        Assert.Equal("Bilgisayar Mühendisliği", data.DepartmentName);
        Assert.Equal("10000000146", data.Fields.NationalId);
        Assert.Null(data.Photo);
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

    [Fact]
    public async Task Country_list_starts_with_turkey_and_lists_cities()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");

        var countries = (await client.GetFromJsonAsync<List<CountryItem>>("/api/reference/countries", TestUsers.Json))!;

        Assert.Equal("Türkiye", countries[0].Name);
        Assert.Contains("Köln", countries.Single(c => c.Code == "DE").Cities);
    }

    [Fact]
    public async Task Family_living_abroad_is_saved_with_country_and_city()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");

        var response = await client.PostAsJsonAsync(SubmitUrl, new InfoFormRequest(ValidFields() with
        {
            FamilyCountryCode = "DE",
            FamilyCity = "Köln"
        }, DeclarationAccepted: true), TestUsers.Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = (await client.GetFromJsonAsync<InfoFormResponse>(MyFormUrl, TestUsers.Json))!;
        Assert.Equal("DE", saved.Fields!.FamilyCountryCode);
        Assert.Equal("Köln", saved.Fields.FamilyCity);
        Assert.Null(saved.Fields.FamilyProvinceCode);              // il yalnızca Türkiye için tutulur
        Assert.Equal("Köln, Almanya", saved.FamilyProvinceName);
    }

    [Fact]
    public async Task Family_city_outside_the_list_is_rejected()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");

        var response = await client.PostAsJsonAsync(SubmitUrl, new InfoFormRequest(ValidFields() with
        {
            FamilyCountryCode = "DE",
            FamilyCity = "Serbest yazılmış şehir"
        }, DeclarationAccepted: true), TestUsers.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("familyCity", await response.Content.ReadAsStringAsync());
    }

    /// <summary>Tüm zorunlu alanları dolu, geçerli bir form (Konya doğumlu, ailesi Ankara'da).</summary>
    internal static InfoFormFields ValidFields() => EmptyFields() with
    {
        NationalId = "10000000146",
        BloodType = BloodType.AbPositive,
        MobilePhone = "0532 123 45 67",
        PersonalEmail = "mehmet@example.com",
        BirthProvinceCode = 42,
        BirthDate = new DateOnly(2003, 5, 10),
        Housing = StudentHousing.KykDormitory,
        FamilyProvinceCode = 6,
        FamilyPhone = "0332 000 00 00",
        HasReportedDisability = false,
        HasChronicCondition = false,
        IsMartyrOrVeteranRelative = false,
        GrewUpInStateCare = false,
        Mother = new ParentInfo("Ayşe Yılmaz", null, null, false, null, null, EducationLevel.Primary, true, null),
        Father = new ParentInfo("Ali Yılmaz", null, "Memur", true, "Valilik", 25000m, EducationLevel.HighSchool, true, null),
        ParentsRelationship = ParentsRelationship.Together,
        HasDisabledFamilyMember = false,
        HouseholdMonthlyIncome = 25000m,
        FamilyHome = FamilyHome.Rented,
        OwnsCar = true,
        SiblingsInPrimarySchool = 0,
        SiblingsInHighSchool = 1,
        SiblingsInUniversityInCity = 0,
        SiblingsInUniversityOutOfCity = 1,
        SiblingCount = 2,
        ReceivesScholarship = false,
        Employment = StudentEmployment.None,
        HouseholdSize = 4,
        RealEstateCount = 0,
        VehicleCount = 1,
        HasUnreportedHealthIssue = false,
        IsNationalAthlete = false,
        IsDisasterVictim = false
    };

    internal static InfoFormFields EmptyFields() => new(
        null, null, null, null, null, null, null, null, null, null, null, null, null,
        null, null, null, null, null, null, null,
        null, null,
        null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null,
        null, null, null, null, null, null, null, null, null, null);

    private async Task SaveAsync(HttpClient client, InfoFormFields fields)
    {
        var response = await client.PostAsJsonAsync(SubmitUrl, new InfoFormRequest(fields, true), TestUsers.Json);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<Dictionary<string, string>> ErrorsAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("errors").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!);
    }

    private static string StudentFormUrl(Student student) => $"/api/students/{student.Id}/info-form";

    private static string StudentPdfUrl(Student student) => $"/api/students/{student.Id}/info-form/pdf";

    private sealed record Seed(Student Mehmet, Student Elif, Student Zeynep);

    private sealed class CapturingPdfWriter : IInfoFormPdfWriter
    {
        public InfoFormPdfData? Last { get; private set; }

        public byte[] Write(InfoFormPdfData data)
        {
            Last = data;
            return "%PDF-test"u8.ToArray();
        }
    }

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
