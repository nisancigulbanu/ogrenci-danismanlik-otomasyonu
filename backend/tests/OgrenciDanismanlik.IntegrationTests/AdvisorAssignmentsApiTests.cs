using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.AdvisorAssignments;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Auditing;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>Danışman atama API'si ve yetki kuralları (rapor F11, Senaryo 5).</summary>
[Collection(DatabaseCollection.Name)]
public class AdvisorAssignmentsApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string DepartmentAdmin = "bolum.admin";
    private const string AssignUrl = "/api/advisor-assignments";
    private const string StudentsUrl = "/api/advisor-assignments/students";
    private const string SecretNote = "GİZLİ-ATAMA-NOTU";

    private static readonly DateOnly Today = TestClock.Today;
    private Seed _seed = null!;
    private HttpClient _admin = null!;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        _seed = await SeedAsync();
        _admin = await TestUsers.ClientForAsync(fixture.Factory, DepartmentAdmin);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Unassigned_student_gets_manual_assignment()
    {
        var result = await AssignOkAsync([_seed.New1.Id], _seed.A1, "  İlk atama  ");

        Assert.Equal(new AssignAdvisorResult(Assigned: 1, Unchanged: 0), result);
        await using var db = fixture.CreateContext();
        var assignment = await db.AdvisorAssignments.SingleAsync(a => a.StudentId == _seed.New1.Id);
        Assert.Equal(_seed.A1.Id, assignment.AdvisorId);
        Assert.Equal(AssignmentSource.Manual, assignment.Source);
        Assert.Equal(Today, assignment.StartDate);
        Assert.Null(assignment.EndDate);
        Assert.Equal("İlk atama", assignment.Note);
    }

    [Fact]
    public async Task Reassignment_closes_old_assignment_and_keeps_history()
    {
        await AssignOkAsync([_seed.Mehmet.Id], _seed.A2);

        await using var db = fixture.CreateContext();
        var history = await db.AdvisorAssignments.Where(a => a.StudentId == _seed.Mehmet.Id).OrderBy(a => a.Id).ToListAsync();
        Assert.Equal(2, history.Count);                                  // eski kayıt silinmedi
        Assert.Equal(_seed.A1.Id, history[0].AdvisorId);
        Assert.Equal(Today, history[0].EndDate);                         // kapatıldı
        Assert.Equal(_seed.A2.Id, history[1].AdvisorId);
        Assert.Null(history[1].EndDate);                                 // tek aktif atama
        Assert.Equal(Today, history[1].StartDate);
    }

    [Fact]
    public async Task Bulk_assignment_counts_assigned_and_unchanged()
    {
        var result = await AssignOkAsync([_seed.Mehmet.Id, _seed.Elif.Id, _seed.New1.Id, _seed.New2.Id], _seed.A1);

        Assert.Equal(new AssignAdvisorResult(Assigned: 2, Unchanged: 2), result);
        await using var db = fixture.CreateContext();
        // Zaten A1'de olanlar için yeni kayıt açılmadı
        Assert.Equal(1, await db.AdvisorAssignments.CountAsync(a => a.StudentId == _seed.Mehmet.Id));
        Assert.Equal(4, await db.AdvisorAssignments.CountAsync(a => a.AdvisorId == _seed.A1.Id && a.EndDate == null));
    }

    [Fact]
    public async Task Bulk_assignment_is_all_or_nothing()
    {
        // Mehmet'in ataması kapatılacak, New1 atanacaktı; ama mezun öğrenci olduğu için hiçbiri yapılmamalı
        var response = await PostAsync([_seed.Mehmet.Id, _seed.New1.Id, _seed.Graduate.Id], _seed.A2);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(_seed.Graduate.StudentNumber, (await ProblemAsync(response)).Title);
        await AssertNoAssignmentChangeAsync();
    }

    [Fact]
    public async Task Inactive_student_cannot_be_assigned()
    {
        var response = await PostAsync([_seed.Inactive.Id], _seed.A1);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertNoAssignmentChangeAsync();
    }

    [Fact]
    public async Task Frozen_student_can_be_assigned()
    {
        var result = await AssignOkAsync([_seed.Frozen.Id], _seed.A1);
        Assert.Equal(1, result.Assigned);
    }

    [Fact]
    public async Task Inactive_advisor_cannot_receive_students()
    {
        var response = await PostAsync([_seed.New1.Id], _seed.InactiveAdvisor);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Pasif danışmana atama yapılamaz.", (await ProblemAsync(response)).Title);
        await AssertNoAssignmentChangeAsync();
    }

    [Fact]
    public async Task Other_department_student_is_not_found_and_nothing_changes()
    {
        var response = await PostAsync([_seed.New1.Id, _seed.OtherDeptStudent.Id], _seed.A1);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertNoAssignmentChangeAsync();
    }

    [Fact]
    public async Task Other_department_advisor_is_not_found()
    {
        var response = await PostAsync([_seed.New1.Id], _seed.OtherDeptAdvisor);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertNoAssignmentChangeAsync();
    }

    [Fact]
    public async Task Invalid_request_returns_400()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync([], _seed.A1)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync([_seed.New1.Id, _seed.New1.Id], _seed.A1)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await PostAsync([_seed.New1.Id], _seed.A1, new string('x', AdvisorAssignmentRules.NoteMaxLength + 1))).StatusCode);
    }

    [Theory]
    [InlineData("ayse.kaya")]
    [InlineData("220201034")]
    [InlineData("sistem.admin")]
    public async Task Other_roles_cannot_use_assignment_endpoints(string userName)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, userName);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(StudentsUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/advisors")).StatusCode);
        if (userName != "ayse.kaya")   // danışman kendi öğrencisinin geçmişini görür (ayrı testte)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(HistoryUrl(_seed.Mehmet))).StatusCode);
        }
        var post = await client.PostAsJsonAsync(AssignUrl, new AssignAdvisorRequest([_seed.New1.Id], _seed.A1.Id, null), TestUsers.Json);
        Assert.Equal(HttpStatusCode.Forbidden, post.StatusCode);
        await AssertNoAssignmentChangeAsync();
    }

    [Fact]
    public async Task Assignment_is_audited_without_note_text()
    {
        await AssignOkAsync([_seed.Mehmet.Id], _seed.A2, SecretNote);

        await using var db = fixture.CreateContext();
        var logs = await db.AuditLogs.Where(l => l.EntityType == nameof(AdvisorAssignment)).ToListAsync();
        Assert.Contains(logs, l => l.Action == AuditActions.Updated && l.Details!.Contains("EndDate"));   // eski atama kapatıldı
        var created = Assert.Single(logs, l => l.Action == AuditActions.Created);
        Assert.Equal(_seed.AdminUserId, created.UserId);
        Assert.Contains("\"Source\":\"Manual\"", created.Details);
        Assert.Contains($"\"Note\":\"{AuditSaveChangesInterceptor.MaskedValue}\"", created.Details);
        Assert.False(await db.AuditLogs.AnyAsync(l => l.Details!.Contains(SecretNote)));
    }

    [Fact]
    public async Task History_lists_active_first_then_newest()
    {
        await AssignOkAsync([_seed.Mehmet.Id], _seed.A2, "Değişiklik");

        var history = await _admin.GetFromJsonAsync<AssignmentHistory>(HistoryUrl(_seed.Mehmet), TestUsers.Json);

        Assert.Equal(_seed.Mehmet.StudentNumber, history!.StudentNumber);
        Assert.Collection(history.Items,
            active =>
            {
                Assert.True(active.IsActive);
                Assert.Equal(_seed.A2.Id, active.AdvisorId);
                Assert.Equal(AssignmentSource.Manual, active.Source);
                Assert.Equal("Değişiklik", active.Note);
            },
            old =>
            {
                Assert.False(old.IsActive);
                Assert.Equal(_seed.A1.Id, old.AdvisorId);
                Assert.Equal(Today, old.EndDate);
                Assert.Equal(AssignmentSource.Obis, old.Source);
            });

        await using var db = fixture.CreateContext();
        Assert.True(await db.AuditLogs.AnyAsync(l => l.Action == AuditActions.StudentViewed && l.EntityId == _seed.Mehmet.Id.ToString()));
    }

    [Fact]
    public async Task History_of_other_department_student_is_forbidden_and_unknown_is_not_found()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await _admin.GetAsync(HistoryUrl(_seed.OtherDeptStudent))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.GetAsync("/api/students/999999/advisor-assignments")).StatusCode);
    }

    [Fact]
    public async Task Advisor_sees_history_of_own_active_student_only()
    {
        await AssignOkAsync([_seed.Elif.Id], _seed.A2, null);   // Elif artık A2'de; geçmişinde A1 de var
        var a1 = await TestUsers.ClientForAsync(fixture.Factory, "ayse.kaya");

        var history = (await a1.GetFromJsonAsync<AssignmentHistory>(HistoryUrl(_seed.Mehmet), TestUsers.Json))!;
        var current = Assert.Single(history.Items);
        Assert.Equal((_seed.A1.Id, true), (current.AdvisorId, current.IsActive));

        // Eski öğrencisi ve başka danışmanın öğrencisi: URL'deki id değiştirilerek açılamaz
        Assert.Equal(HttpStatusCode.Forbidden, (await a1.GetAsync(HistoryUrl(_seed.Elif))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await a1.GetAsync(HistoryUrl(_seed.Zeynep))).StatusCode);
    }

    [Fact]
    public async Task Student_list_shows_only_assignable_students_of_own_department_with_summary()
    {
        var list = await ListAsync("");

        // Mezun ve OBİS'te pasif öğrenci varsayılan olarak listelenmez; başka bölümün öğrencisi hiç listelenmez
        Assert.Equal(
            new[] { _seed.Can, _seed.Elif, _seed.Frozen, _seed.Mehmet, _seed.New1, _seed.New2, _seed.Zeynep }.Select(s => s.StudentNumber).Order(),
            list.Items.Select(i => i.StudentNumber).Order());
        Assert.All(list.Items, i => Assert.True(i.CanAssign));
        Assert.Equal(new AssignmentSummary(TotalStudents: 7, Unassigned: 3, InactiveAdvisor: 1, ObisMismatch: 0), list.Summary);

        var mehmet = list.Items.Single(i => i.Id == _seed.Mehmet.Id);
        Assert.Equal(_seed.A1.Id, mehmet.Assignment!.AdvisorId);
        Assert.Equal("Dr. Öğr. Üyesi Test A1", mehmet.Assignment.AdvisorName);
        Assert.Equal(AssignmentSource.Obis, mehmet.Assignment.Source);
    }

    [Fact]
    public async Task Student_list_can_include_inactive_students_which_cannot_be_assigned()
    {
        var list = await ListAsync("?includeInactive=true");

        Assert.False(list.Items.Single(i => i.Id == _seed.Graduate.Id).CanAssign);
        Assert.False(list.Items.Single(i => i.Id == _seed.Inactive.Id).CanAssign);
        Assert.DoesNotContain(list.Items, i => i.Id == _seed.OtherDeptStudent.Id);
    }

    [Fact]
    public async Task Student_list_filters_by_state_and_advisor()
    {
        Assert.Equal(new[] { _seed.Frozen.Id, _seed.New1.Id, _seed.New2.Id }.Order(),
            (await ListAsync("?state=Unassigned")).Items.Select(i => i.Id).Order());
        var inactive = Assert.Single((await ListAsync("?state=InactiveAdvisor")).Items);
        Assert.Equal(_seed.Can.Id, inactive.Id);
        Assert.False(inactive.Assignment!.AdvisorIsActive);
        Assert.Equal(new[] { _seed.Elif.Id, _seed.Mehmet.Id }.Order(),
            (await ListAsync($"?advisorId={_seed.A1.Id}")).Items.Select(i => i.Id).Order());
        Assert.Equal(HttpStatusCode.BadRequest, (await _admin.GetAsync($"{StudentsUrl}?state=Yok")).StatusCode);
    }

    [Fact]
    public async Task Manual_assignment_differing_from_obis_is_listed_as_mismatch()
    {
        // OBİS'e göre Mehmet'in danışmanı A1; yönetici A2'ye atadı
        await using (var db = fixture.CreateContext())
        {
            await db.Students.Where(s => s.Id == _seed.Mehmet.Id).ExecuteUpdateAsync(u => u.SetProperty(s => s.ObisAdvisorId, _seed.A1.Id));
            await db.Students.Where(s => s.Id == _seed.Elif.Id).ExecuteUpdateAsync(u => u.SetProperty(s => s.ObisAdvisorId, _seed.A1.Id));
        }
        Assert.Empty((await ListAsync("?state=ObisMismatch")).Items);    // OBİS ile aynıysa uyuşmazlık yok

        await AssignOkAsync([_seed.Mehmet.Id], _seed.A2);

        var list = await ListAsync("?state=ObisMismatch");
        var item = Assert.Single(list.Items);
        Assert.Equal(_seed.Mehmet.Id, item.Id);
        Assert.Equal("Dr. Öğr. Üyesi Test A1", item.ObisAdvisorName);
        Assert.Equal(1, list.Summary.ObisMismatch);

        // Yönetici OBİS'teki danışmana geri atarsa uyuşmazlık kalkar
        await AssignOkAsync([_seed.Mehmet.Id], _seed.A1);
        Assert.Empty((await ListAsync("?state=ObisMismatch")).Items);
    }

    [Fact]
    public async Task Advisor_list_shows_own_department_with_active_student_counts()
    {
        var page = await _admin.GetFromJsonAsync<PagedResult<AdvisorListItem>>("/api/advisors", TestUsers.Json);

        Assert.Equal([("A1", 2), ("A2", 1)], page!.Items.Select(a => (a.StaffCode, a.ActiveStudentCount)));   // pasif ve EE danışmanı yok
        Assert.Equal(2, page.TotalCount);

        var withInactive = await _admin.GetFromJsonAsync<PagedResult<AdvisorListItem>>("/api/advisors?includeInactive=true", TestUsers.Json);
        Assert.Contains(withInactive!.Items, a => a.StaffCode == "A3" && !a.IsActive && a.ActiveStudentCount == 1);

        var paged = await _admin.GetFromJsonAsync<PagedResult<AdvisorListItem>>("/api/advisors?page=2&pageSize=1", TestUsers.Json);
        Assert.Equal("A2", Assert.Single(paged!.Items).StaffCode);
    }

    private async Task AssertNoAssignmentChangeAsync()
    {
        await using var db = fixture.CreateContext();
        Assert.False(await db.AdvisorAssignments.AnyAsync(a => a.Source == AssignmentSource.Manual || a.EndDate != null));
        Assert.Equal(4, await db.AdvisorAssignments.CountAsync());
    }

    private async Task<AssignmentStudentList> ListAsync(string query) =>
        (await _admin.GetFromJsonAsync<AssignmentStudentList>(StudentsUrl + query, TestUsers.Json))!;

    private Task<HttpResponseMessage> PostAsync(IReadOnlyList<int> studentIds, Advisor advisor, string? note = null) =>
        _admin.PostAsJsonAsync(AssignUrl, new AssignAdvisorRequest(studentIds, advisor.Id, note), TestUsers.Json);

    private async Task<AssignAdvisorResult> AssignOkAsync(IReadOnlyList<int> studentIds, Advisor advisor, string? note = null)
    {
        var response = await PostAsync(studentIds, advisor, note);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AssignAdvisorResult>(TestUsers.Json))!;
    }

    private static async Task<ProblemDetails> ProblemAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ProblemDetails>())!;

    private static string HistoryUrl(Student student) => $"/api/students/{student.Id}/advisor-assignments";

    private sealed record Seed(
        Student Mehmet, Student Elif, Student Zeynep, Student Can, Student New1, Student New2, Student Frozen,
        Student Graduate, Student Inactive, Student OtherDeptStudent,
        Advisor A1, Advisor A2, Advisor InactiveAdvisor, Advisor OtherDeptAdvisor, string AdminUserId);

    /// <summary>
    /// BM bölümü: A1 (Mehmet, Elif), A2 (Zeynep), A3 pasif (Can). Danışmansız: New1, New2, Frozen (kaydı dondurulmuş).
    /// Mezun ve OBİS'te pasif öğrenci de danışmansız. EE bölümü: ayrı bir danışman ve öğrenci.
    /// </summary>
    private async Task<Seed> SeedAsync()
    {
        await using var db = fixture.CreateContext();
        var bm = new Department { Code = "BM", Name = "Bilgisayar Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var ee = new Department { Code = "EE", Name = "Elektrik-Elektronik Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var a1 = TestData.Advisor("A1", bm);
        var a2 = TestData.Advisor("A2", bm);
        var a3 = TestData.Advisor("A3", bm);
        a3.IsActive = false;
        var e1 = TestData.Advisor("E1", ee);

        var mehmet = TestData.Student("220201034", bm);
        var elif = TestData.Student("230201012", bm);
        var zeynep = TestData.Student("220201112", bm);
        var can = TestData.Student("230201078", bm);
        var new1 = TestData.Student("260201041", bm);
        var new2 = TestData.Student("260201042", bm);
        var frozen = TestData.Student("240201019", bm);
        frozen.Status = StudentStatus.Frozen;
        var graduate = TestData.Student("190201001", bm);
        graduate.Status = StudentStatus.Graduated;
        var inactive = TestData.Student("200201002", bm);
        inactive.IsActive = false;
        var otherDept = TestData.Student("230301005", ee);

        db.AddRange(a1, a2, a3, e1, mehmet, elif, zeynep, can, new1, new2, frozen, graduate, inactive, otherDept);
        db.AdvisorAssignments.AddRange(
            TestData.Assignment(mehmet, a1), TestData.Assignment(elif, a1), TestData.Assignment(zeynep, a2), TestData.Assignment(can, a3));
        await db.SaveChangesAsync();

        await TestUsers.CreateAsync(fixture.Factory, "ayse.kaya", Roles.Advisor, advisorId: a1.Id);
        await TestUsers.CreateAsync(fixture.Factory, "220201034", Roles.Student, studentId: mehmet.Id);
        var admin = await TestUsers.CreateAsync(fixture.Factory, DepartmentAdmin, Roles.DepartmentAdmin, departmentId: bm.Id);
        await TestUsers.CreateAsync(fixture.Factory, "sistem.admin", Roles.SystemAdmin);

        return new Seed(mehmet, elif, zeynep, can, new1, new2, frozen, graduate, inactive, otherDept, a1, a2, a3, e1, admin.Id);
    }
}
