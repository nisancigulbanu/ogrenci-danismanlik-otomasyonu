using System.Net;
using System.Net.Http.Json;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Scholarships;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Application.Students.Filters;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>
/// Özel (dinamik) filtre (8.3): "alan:işlem:değer" koşulları, VE ile; form koşulları yalnızca gönderilmiş formda;
/// yetki ve doğrulama; her katalog alanının SQL'e çevrildiği; Excel ve işlem kaydı.
/// </summary>
[Collection(DatabaseCollection.Name)]
public class StudentCustomFiltersApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        await SeedAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    // OBS
    [InlineData("c=gpa:gt:3.30", new[] { "Ali", "Ayşe", "Deniz" })]              // OBS alanı: taslak formdan bağımsız
    [InlineData("c=gpa:between:2.50..3.50", new[] { "Ali", "Veli" })]
    [InlineData("c=totalEcts:gte:200", new[] { "Ali" })]
    [InlineData("c=obisStatus:in:Frozen", new[] { "Veli" })]
    // Yaş (doğum tarihinden; bugün Ali'nin 25. doğum günü, Ayşe'nin 30. doğum günü yarın)
    [InlineData("c=age:gte:25", new[] { "Ali", "Ayşe" })]                        // Deniz de 25 ama formu taslakta
    [InlineData("c=age:eq:25", new[] { "Ali" })]
    [InlineData("c=age:eq:29", new[] { "Ayşe" })]
    [InlineData("c=age:gte:30", new string[0])]
    [InlineData("c=age:lt:25", new[] { "Veli" })]
    [InlineData("c=age:ne:25", new[] { "Ayşe", "Veli" })]                        // formu olmayan Can ≠'ye de girmez
    [InlineData("c=age:between:20..25", new[] { "Ali", "Veli" })]
    // Bilgi formu
    [InlineData("c=birthProvince:in:42,6", new[] { "Ali", "Veli" })]
    [InlineData("c=birthProvince:nin:42", new[] { "Ayşe", "Veli" })]
    [InlineData("c=disabilityPercentage:gte:40", new[] { "Ali" })]
    [InlineData("c=reportedDisability:eq:false", new[] { "Ayşe", "Veli" })]
    [InlineData("c=perCapitaIncome:lte:5000", new[] { "Veli" })]
    [InlineData("c=studyingSiblings:eq:2", new[] { "Ali" })]
    [InlineData("c=ownsCar:eq:true", new[] { "Ali" })]
    [InlineData("c=ownsCar:eq:false", new[] { "Ayşe", "Veli" })]
    [InlineData("c=bloodType:in:AbPositive,ZeroNegative", new[] { "Ayşe" })]
    [InlineData("c=housing:empty", new[] { "Can" })]                             // taslakta doldurulmuş alan cevaplanmış sayılır
    [InlineData("c=bloodType:empty", new[] { "Ali", "Can", "Deniz", "Veli" })]
    // Form ve burs
    [InlineData("c=formStatus:in:Draft,NotStarted", new[] { "Can", "Deniz" })]
    [InlineData("c=formStatus:nin:Submitted", new[] { "Can", "Deniz" })]
    [InlineData("c=formPercent:eq:0", new[] { "Can" })]
    [InlineData("c=kyk:eq:true", new[] { "Ali" })]
    [InlineData("c=kyk:eq:false", new[] { "Ayşe", "Veli" })]                     // formu gönderilmemişin burs durumu bilinmez
    [InlineData("c=scholarshipCount:gte:1", new[] { "Ali" })]
    // Danışmanlık
    [InlineData("c=meetingCount:gte:1", new[] { "Ali", "Veli" })]
    [InlineData("c=lastMeetingDate:empty", new[] { "Ayşe", "Can", "Deniz" })]
    [InlineData("c=followUp:eq:true", new[] { "Ali" })]
    // Birden çok koşul (VE) ve hazır filtrelerle birlikte
    [InlineData("c=gpa:gt:3.30&c=age:gte:25", new[] { "Ali", "Ayşe" })]
    [InlineData("c=gpa:gt:2&c=gpa:lt:3", new[] { "Veli" })]
    [InlineData("c=gpa:gt:3.30&birthProvinceCode=42", new[] { "Ali" })]
    public async Task Conditions_filter_the_list(string filter, string[] expected)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");

        Assert.Equal(expected.Order(), await FirstNamesAsync(client, filter));
    }

    [Fact]
    public async Task Advisor_filters_only_within_own_students()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "a1");

        Assert.Equal(["Ali", "Deniz"], await FirstNamesAsync(client, "c=gpa:gt:3.30"));        // Ayşe A2'nin öğrencisi
        Assert.Empty(await FirstNamesAsync(client, "c=bloodType:in:AbPositive"));
    }

    [Fact]
    public async Task Department_admin_does_not_see_other_departments()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");

        Assert.DoesNotContain("Ece", await FirstNamesAsync(client, "c=gpa:gte:0"));   // Ece başka bölümde, GANO 3,90
    }

    [Fact]
    public async Task Score_condition_uses_the_same_calculation_as_the_preset_filter()
    {
        var admin = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");
        var response = await admin.PutAsJsonAsync("/api/settings/scholarship-scoring",
            ScholarshipScoringConfig.Defaults with { NetMinimumWage = 22_000m }, TestUsers.Json);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var scored = await FirstNamesAsync(admin, "scoreMin=0");
        Assert.Equal(["Ali", "Ayşe", "Veli"], scored);                                  // puanı hesaplanabilenler
        Assert.Equal(scored, await FirstNamesAsync(admin, "c=scholarshipScore:gte:0"));
        var top = (await ListAsync(admin, "scoreMin=0")).Items.Max(i => i.ScholarshipScore)!.Value;
        Assert.Equal(await FirstNamesAsync(admin, $"scoreMin={top}"), await FirstNamesAsync(admin, $"c=scholarshipScore:gte:{top}"));
        Assert.Equal(await FirstNamesAsync(admin, "needsMealScholarship=true"), await FirstNamesAsync(admin, "c=needsMealScholarship:eq:true"));
    }

    [Theory]
    [InlineData("c=foo:eq:1", "Bilinmeyen filtre alanı: 'foo'.")]
    [InlineData("c=gpa", "Koşul anlaşılamadı")]
    [InlineData("c=gpa:in:3", "'GANO' için bu işlem kullanılamaz")]
    [InlineData("c=gpa:gt:5", "'GANO' 0 ile 4 arasında olmalıdır.")]
    [InlineData("c=gpa:gt:3.333", "en fazla 2 ondalık")]
    [InlineData("c=gpa:gt:3,30", "en fazla 2 ondalık")]
    [InlineData("c=gpa:between:3..2", "alt sınırı üst sınırdan büyük olamaz")]
    [InlineData("c=gpa:empty", "'GANO' için bu işlem kullanılamaz")]
    [InlineData("c=age:gt:abc", "'Yaş' tam sayı olmalıdır.")]
    [InlineData("c=age:gt:", "'Yaş' için bir değer girin.")]
    [InlineData("c=age:empty:3", "değer almaz")]
    [InlineData("c=birthProvince:in:82", "geçersiz seçenek")]
    [InlineData("c=bloodType:in:Purple", "geçersiz seçenek")]
    [InlineData("c=bloodType:in:1", "geçersiz seçenek")]                       // enum'un sayı değeri kabul edilmez
    [InlineData("c=ownsCar:eq:evet", "true ya da false")]
    [InlineData("c=ownsCar:empty", "için bu işlem kullanılamaz")]
    [InlineData("c=enrolledOn:gt:2026-13-01", "geçerli bir tarih")]
    public async Task Invalid_conditions_return_400_with_a_message(string filter, string message)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");

        var response = await client.GetAsync($"/api/students?{filter}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(message, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task At_most_ten_conditions()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/students?" + string.Join("&", Enumerable.Repeat("c=gpa:gte:0", 10)))).StatusCode);
        var response = await client.GetAsync("/api/students?" + string.Join("&", Enumerable.Repeat("c=gpa:gte:0", 11)));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("En fazla 10 özel koşul", await response.Content.ReadAsStringAsync());
    }

    /// <summary>Katalogdaki her alan ve her işlem veritabanında çalışır (SQL'e çevrilemeyen ifade 500 verirdi).</summary>
    [Fact]
    public async Task Every_catalog_field_and_operator_translates()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");
        var catalog = (await client.GetFromJsonAsync<StudentFilterCatalogResponse>("/api/students/filter-fields", TestUsers.Json))!;

        var failures = new List<string>();
        foreach (var field in catalog.Fields)
        {
            foreach (var op in field.Operators)
            {
                var value = op == "empty" ? "" : field.Type switch
                {
                    FilterFieldType.Number => op == "between" ? $"{field.Min}..{field.Max}" : $"{field.Min}",
                    FilterFieldType.Date => op == "between" ? "2000-01-01..2030-12-31" : "2000-01-01",
                    FilterFieldType.Boolean => "true",
                    _ => string.Join(",", field.Options!.Take(2).Select(o => o.Value))
                };
                var condition = op == "empty" ? $"{field.Key}:empty" : $"{field.Key}:{op}:{value}";
                var response = await client.GetAsync($"/api/students?c={Uri.EscapeDataString(condition)}");
                if (response.StatusCode != HttpStatusCode.OK)
                {
                    failures.Add($"{condition} → {(int)response.StatusCode}");
                }
            }
        }
        Assert.Empty(failures);
    }

    [Fact]
    public async Task Catalog_groups_fields_and_marks_obis_ones()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "a1");

        var catalog = (await client.GetFromJsonAsync<StudentFilterCatalogResponse>("/api/students/filter-fields", TestUsers.Json))!;

        var gpa = catalog.Fields.Single(f => f.Key == "gpa");
        Assert.True(gpa.IsObis);
        Assert.Equal("OBS", gpa.Group);
        Assert.Equal(2, gpa.Decimals);
        Assert.Equal(4, gpa.Max);
        Assert.False(catalog.Fields.Single(f => f.Key == "age").IsObis);
        Assert.Equal(81, catalog.Fields.Single(f => f.Key == "birthProvince").Options!.Count);
        Assert.Contains(catalog.Operators, o => o is { Key: "gte", Label: "≥" });
        Assert.Equal(10, catalog.MaxConditions);
        // KVKK: kimlik, iletişim ve serbest metin alanları katalogda yok
        var keys = catalog.Fields.Select(f => f.Key.ToLowerInvariant()).ToList();
        Assert.DoesNotContain(keys, k => k.Contains("nationalid") || k.Contains("phone") || k.Contains("email")
            || k.Contains("address") || k.Contains("description") || k.Contains("fullname"));
    }

    [Theory]
    [InlineData("ali")]
    [InlineData("sistem.admin")]
    public async Task Only_advisors_and_department_admin_use_custom_filters(string user)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, user);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/students/filter-fields")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/students?c=gpa:gt:1")).StatusCode);
    }

    [Fact]
    public async Task Excel_has_the_rows_of_the_filtered_list_and_the_conditions_are_audited()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");
        const string filter = "c=gpa:gt:3.30&c=age:gte:25&sort=number";

        var list = await ListAsync(client, filter);
        var response = await client.GetAsync($"/api/students/export?{filter}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var workbook = new XLWorkbook(await response.Content.ReadAsStreamAsync());
        var numbers = workbook.Worksheet("Öğrenciler").RowsUsed().Skip(1).Select(r => r.Cell(1).GetString()).ToList();
        Assert.Equal(list.Items.Select(i => i.StudentNumber), numbers);
        Assert.Equal(["220201001", "220201002"], numbers);

        await using var db = fixture.CreateContext();
        var log = await db.AuditLogs.SingleAsync(l => l.Action == AuditActions.StudentListExported);
        Assert.Equal("2 satır; filtreler: kosullar=gpa:gt:3.30; age:gte:25", log.Details);
    }

    private static async Task<PagedResult<StudentListItem>> ListAsync(HttpClient client, string filter)
    {
        var response = await client.GetAsync($"/api/students?pageSize=100&{filter}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PagedResult<StudentListItem>>(TestUsers.Json))!;
    }

    private static async Task<List<string>> FirstNamesAsync(HttpClient client, string filter) =>
        (await ListAsync(client, filter)).Items.Select(i => i.FirstName).Order().ToList();

    /// <summary>
    /// BM bölümü. A1: Ali (GANO 3,40, 230 AKTS, bugün 25 yaşında, Konya doğumlu, %40 raporlu engel, kişi başı 10.000 ₺,
    /// 2 okuyan kardeş, araba, KYK kredisi, iki not — sonuncusunda takip), Veli (GANO 2,90, kaydı dondurulmuş, 20 yaşında,
    /// Ankara doğumlu, kişi başı 4.000 ₺, bir not), Can (GANO 1,90, formu yok) ve Deniz (GANO 3,80, taslak form:
    /// 25 yaşında, Konya doğumlu, %60 engel — form koşullarına girmez). A2: Ayşe (GANO 3,60, yarın 30 yaşında,
    /// İstanbul doğumlu, AB Rh+). Başka bölüm: Ece (GANO 3,90).
    /// </summary>
    private async Task SeedAsync()
    {
        var today = TestClock.Today;
        await using var db = fixture.CreateContext();
        var bm = new Department { Code = "BM", Name = "Bilgisayar Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var ee = new Department { Code = "EE", Name = "Elektrik Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var a1 = TestData.Advisor("A1", bm);
        var a2 = TestData.Advisor("A2", bm);
        var e1 = TestData.Advisor("E1", ee);
        Student Make(string number, string firstName, decimal gpa, Department department)
        {
            var s = TestData.Student(number, department);
            s.FirstName = firstName;
            s.LastName = "Test";
            s.Gpa = gpa;
            return s;
        }
        var ali = Make("220201001", "Ali", 3.40m, bm);
        ali.TotalEcts = 230;
        var ayse = Make("220201002", "Ayşe", 3.60m, bm);
        var can = Make("220201003", "Can", 1.90m, bm);
        var veli = Make("220201004", "Veli", 2.90m, bm);
        veli.Status = StudentStatus.Frozen;
        var deniz = Make("220201005", "Deniz", 3.80m, bm);
        var ece = Make("230201001", "Ece", 3.90m, ee);
        db.AddRange(a1, a2, e1, ali, ayse, can, veli, deniz, ece);
        db.AdvisorAssignments.AddRange(
            TestData.Assignment(ali, a1), TestData.Assignment(veli, a1), TestData.Assignment(can, a1), TestData.Assignment(deniz, a1),
            TestData.Assignment(ayse, a2), TestData.Assignment(ece, e1));
        await db.SaveChangesAsync();

        var aliForm = Form(ali.Id, today.AddYears(-25), birth: 42, income: 40_000m, size: 4);
        aliForm.HasReportedDisability = true;
        aliForm.DisabilityPercentage = 40;
        aliForm.SiblingsInPrimarySchool = 1;
        aliForm.SiblingsInUniversityInCity = 1;
        aliForm.OwnsCar = true;
        aliForm.ReceivesScholarship = true;
        var ayseForm = Form(ayse.Id, today.AddYears(-30).AddDays(1), birth: 34, income: 30_000m, size: 3);
        ayseForm.BloodType = BloodType.AbPositive;
        var denizForm = Form(deniz.Id, today.AddYears(-25), birth: 42, income: 10_000m, size: 2);
        denizForm.HasReportedDisability = true;
        denizForm.DisabilityPercentage = 60;
        denizForm.SubmittedAt = null;
        db.StudentInfoForms.AddRange(
            aliForm, ayseForm, denizForm,
            Form(veli.Id, today.AddYears(-20).AddDays(-1), birth: 6, income: 20_000m, size: 5),
            Form(ece.Id, today.AddYears(-22), birth: 6, income: 20_000m, size: 4));
        db.StudentScholarships.Add(new StudentScholarship
        {
            StudentId = ali.Id, Type = ScholarshipType.KykLoan, MonthlyAmount = 3000, IsRepayable = true, CreatedAt = DateTime.UtcNow
        });
        db.MeetingNotes.AddRange(
            Note(ali, a1, today.AddDays(-40), followUp: false),
            Note(ali, a1, today.AddDays(-10), followUp: true),
            Note(veli, a1, today.AddDays(-5), followUp: false));
        await db.SaveChangesAsync();

        await TestUsers.CreateAsync(fixture.Factory, "a1", Roles.Advisor, advisorId: a1.Id);
        await TestUsers.CreateAsync(fixture.Factory, "ali", Roles.Student, studentId: ali.Id);
        await TestUsers.CreateAsync(fixture.Factory, "bolum.admin", Roles.DepartmentAdmin, departmentId: bm.Id);
        await TestUsers.CreateAsync(fixture.Factory, "sistem.admin", Roles.SystemAdmin);
    }

    private static MeetingNote Note(Student student, Advisor advisor, DateOnly date, bool followUp) => new()
    {
        StudentId = student.Id, AdvisorId = advisor.Id, AuthorTitle = advisor.Title, AuthorFullName = "Test A1",
        MeetingDate = date, MeetingType = MeetingType.InPerson, Topic = MeetingTopic.AcademicStatus, Summary = "Görüşüldü.",
        RequiresFollowUp = followUp, FollowUpReason = followUp ? "GANO düşüşü" : null, CreatedAt = DateTime.UtcNow
    };

    private static StudentInfoForm Form(int studentId, DateOnly birthDate, int birth, decimal income, int size) => new()
    {
        StudentId = studentId,
        BirthDate = birthDate,
        BirthProvinceCode = birth,
        FamilyProvinceCode = birth,
        HasReportedDisability = false,
        IsMartyrOrVeteranRelative = false,
        Housing = StudentHousing.KykDormitory,
        MotherIsAlive = true,
        FatherIsAlive = true,
        ParentsRelationship = ParentsRelationship.Together,
        HouseholdSize = size,
        HouseholdMonthlyIncome = income,
        SiblingsInPrimarySchool = 0,
        SiblingsInHighSchool = 0,
        SiblingsInUniversityInCity = 0,
        SiblingsInUniversityOutOfCity = 0,
        FamilyHome = FamilyHome.Rented,
        Employment = StudentEmployment.None,
        ReceivesScholarship = false,
        SubmittedAt = DateTime.UtcNow
    };
}
