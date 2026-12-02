using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.AdvisorAssignments;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>
/// Danışman atamaları API'si, salt okunur (6.2): atamalar yalnızca OBİS'ten gelir; bölüm yetkilisi kendi bölümünü görür,
/// hiçbir rol atama yapamaz.
/// </summary>
[Collection(DatabaseCollection.Name)]
public class AdvisorAssignmentsApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string DepartmentAdmin = "bolum.admin";
    private const string StudentsUrl = "/api/advisor-assignments/students";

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

    [Theory]
    [InlineData(DepartmentAdmin)]
    [InlineData("ayse.kaya")]
    [InlineData("220201034")]
    [InlineData("sistem.admin")]
    public async Task No_role_can_assign_or_change_an_advisor(string userName)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, userName);
        var body = new { studentIds = new[] { _seed.New1.Id }, advisorId = _seed.A1.Id, note = (string?)null };

        // Atama ucu kaldırıldı (6.2): hiçbir yöntemle atama yapılamaz
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/api/advisor-assignments", body)).StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await client.PostAsJsonAsync(StudentsUrl, body)).StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await client.PutAsJsonAsync(HistoryUrl(_seed.Mehmet), body)).StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await client.DeleteAsync(HistoryUrl(_seed.Mehmet))).StatusCode);

        await using var db = fixture.CreateContext();
        Assert.False(await db.AdvisorAssignments.AnyAsync(a => a.Source == AssignmentSource.Manual || a.EndDate != null));
        Assert.Equal(4, await db.AdvisorAssignments.CountAsync());
    }

    [Theory]
    [InlineData("ayse.kaya")]
    [InlineData("220201034")]
    [InlineData("sistem.admin")]
    public async Task Other_roles_cannot_see_assignment_lists(string userName)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, userName);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(StudentsUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/advisors")).StatusCode);
        if (userName != "ayse.kaya")   // danışman kendi öğrencisinin geçmişini görür (ayrı testte)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(HistoryUrl(_seed.Mehmet))).StatusCode);
        }
    }

    [Fact]
    public async Task History_lists_active_first_then_newest_including_old_manual_assignments()
    {
        // 6.2 öncesinde elle yapılmış eski bir atama geçmişte kalır; aktif atama OBİS'ten
        await using (var db = fixture.CreateContext())
        {
            var active = await db.AdvisorAssignments.SingleAsync(a => a.StudentId == _seed.Mehmet.Id);
            active.StartDate = Today.AddDays(-10);
            db.AdvisorAssignments.Add(new AdvisorAssignment
            {
                StudentId = _seed.Mehmet.Id, AdvisorId = _seed.A2.Id, StartDate = Today.AddDays(-40), EndDate = Today.AddDays(-10),
                Source = AssignmentSource.Manual, Note = "Eski elle atama"
            });
            await db.SaveChangesAsync();
        }

        var history = await _admin.GetFromJsonAsync<AssignmentHistory>(HistoryUrl(_seed.Mehmet), TestUsers.Json);

        Assert.Equal(_seed.Mehmet.StudentNumber, history!.StudentNumber);
        Assert.Collection(history.Items,
            active =>
            {
                Assert.True(active.IsActive);
                Assert.Equal(_seed.A1.Id, active.AdvisorId);
                Assert.Equal(AssignmentSource.Obis, active.Source);
            },
            old =>
            {
                Assert.False(old.IsActive);
                Assert.Equal(_seed.A2.Id, old.AdvisorId);
                Assert.Equal(AssignmentSource.Manual, old.Source);
                Assert.Equal("Eski elle atama", old.Note);
            });

        await using var check = fixture.CreateContext();
        Assert.True(await check.AuditLogs.AnyAsync(l => l.Action == AuditActions.StudentViewed && l.EntityId == _seed.Mehmet.Id.ToString()));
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
        await TestObis.ReassignAsync(fixture.Factory, [_seed.Elif.Id], _seed.A2.Id);   // OBİS'te Elif A2'ye geçti
        var a1 = await TestUsers.ClientForAsync(fixture.Factory, "ayse.kaya");

        var history = (await a1.GetFromJsonAsync<AssignmentHistory>(HistoryUrl(_seed.Mehmet), TestUsers.Json))!;
        var current = Assert.Single(history.Items);
        Assert.Equal((_seed.A1.Id, true), (current.AdvisorId, current.IsActive));

        // Eski öğrencisi ve başka danışmanın öğrencisi: URL'deki id değiştirilerek açılamaz
        Assert.Equal(HttpStatusCode.Forbidden, (await a1.GetAsync(HistoryUrl(_seed.Elif))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await a1.GetAsync(HistoryUrl(_seed.Zeynep))).StatusCode);
    }

    [Fact]
    public async Task Student_list_shows_enrolled_students_of_own_department_with_summary()
    {
        var list = await ListAsync("");

        // Mezun ve OBİS'te pasif öğrenci varsayılan olarak listelenmez; başka bölümün öğrencisi hiç listelenmez
        Assert.Equal(
            new[] { _seed.Can, _seed.Elif, _seed.Frozen, _seed.Mehmet, _seed.New1, _seed.New2, _seed.Zeynep }.Select(s => s.StudentNumber).Order(),
            list.Items.Select(i => i.StudentNumber).Order());
        Assert.Equal(new AssignmentSummary(TotalStudents: 7, Unassigned: 3, InactiveAdvisor: 1), list.Summary);

        var mehmet = list.Items.Single(i => i.Id == _seed.Mehmet.Id);
        Assert.Equal(_seed.A1.Id, mehmet.Assignment!.AdvisorId);
        Assert.Equal("Dr. Öğr. Üyesi Test A1", mehmet.Assignment.AdvisorName);
        Assert.Equal(AssignmentSource.Obis, mehmet.Assignment.Source);
    }

    [Fact]
    public async Task Student_list_can_include_inactive_students()
    {
        var list = await ListAsync("?includeInactive=true");

        Assert.Null(list.Items.Single(i => i.Id == _seed.Graduate.Id).Assignment);
        Assert.Contains(list.Items, i => i.Id == _seed.Inactive.Id);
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
        // "OBİS'ten farklı" filtresi kalktı: elle atama olmadığı için sistem her zaman OBİS ile aynıdır
        Assert.Equal(HttpStatusCode.BadRequest, (await _admin.GetAsync($"{StudentsUrl}?state=ObisMismatch")).StatusCode);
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

    private async Task<AssignmentStudentList> ListAsync(string query) =>
        (await _admin.GetFromJsonAsync<AssignmentStudentList>(StudentsUrl + query, TestUsers.Json))!;

    private static string HistoryUrl(Student student) => $"/api/students/{student.Id}/advisor-assignments";

    private sealed record Seed(
        Student Mehmet, Student Elif, Student Zeynep, Student Can, Student New1, Student New2, Student Frozen,
        Student Graduate, Student Inactive, Student OtherDeptStudent,
        Advisor A1, Advisor A2, Advisor InactiveAdvisor, Advisor OtherDeptAdvisor);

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
        await TestUsers.CreateAsync(fixture.Factory, DepartmentAdmin, Roles.DepartmentAdmin, departmentId: bm.Id);
        await TestUsers.CreateAsync(fixture.Factory, "sistem.admin", Roles.SystemAdmin);

        return new Seed(mehmet, elif, zeynep, can, new1, new2, frozen, graduate, inactive, otherDept, a1, a2, a3, e1);
    }
}
