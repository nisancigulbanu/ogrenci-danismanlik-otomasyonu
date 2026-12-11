using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Auditing;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>"Kim hangi öğrenciyi görebilir" kurallarının testleri (en az yetki ilkesi).</summary>
[Collection(DatabaseCollection.Name)]
public class StudentAccessPolicyTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private Seed _seed = null!;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        _seed = await SeedAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Advisor_sees_only_actively_assigned_students()
    {
        await using var db = fixture.CreateContext();
        var policy = Policy(db, FakeCurrentUser.Advisor(_seed.Advisor1.Id));

        var visible = await policy.VisibleStudents().Select(s => s.StudentNumber).ToListAsync();

        Assert.Equal(["S1"], visible);
        Assert.Equal(StudentAccessResult.Allowed, await policy.CheckDetailAccessAsync(_seed.S1.Id));
        Assert.Equal(StudentAccessResult.Forbidden, await policy.CheckDetailAccessAsync(_seed.S2.Id));
    }

    [Fact]
    public async Task Access_moves_to_new_advisor_when_assignment_changes()
    {
        await using (var db = fixture.CreateContext())
        {
            var current = await db.AdvisorAssignments.SingleAsync(a => a.StudentId == _seed.S1.Id);
            current.EndDate = new DateOnly(2026, 11, 1);
            await db.SaveChangesAsync();
            db.AdvisorAssignments.Add(new AdvisorAssignment
            {
                StudentId = _seed.S1.Id, AdvisorId = _seed.Advisor2.Id, StartDate = new DateOnly(2026, 11, 1), Source = AssignmentSource.Manual
            });
            await db.SaveChangesAsync();
        }

        await using var context = fixture.CreateContext();
        var oldAdvisor = Policy(context, FakeCurrentUser.Advisor(_seed.Advisor1.Id));
        var newAdvisor = Policy(context, FakeCurrentUser.Advisor(_seed.Advisor2.Id));

        Assert.Equal(StudentAccessResult.Forbidden, await oldAdvisor.CheckDetailAccessAsync(_seed.S1.Id));
        Assert.Empty(await oldAdvisor.VisibleStudents().ToListAsync());
        Assert.Equal(StudentAccessResult.Allowed, await newAdvisor.CheckDetailAccessAsync(_seed.S1.Id));
    }

    [Fact]
    public async Task Student_sees_only_self()
    {
        await using var db = fixture.CreateContext();
        var policy = Policy(db, FakeCurrentUser.Student(_seed.S1.Id));

        Assert.Equal(["S1"], await policy.VisibleStudents().Select(s => s.StudentNumber).ToListAsync());
        Assert.Equal(StudentAccessResult.Allowed, await policy.CheckDetailAccessAsync(_seed.S1.Id));
        Assert.Equal(StudentAccessResult.Forbidden, await policy.CheckDetailAccessAsync(_seed.S2.Id));
    }

    [Fact]
    public async Task Department_admin_opens_every_student_of_own_department_only()
    {
        await using var db = fixture.CreateContext();
        var policy = Policy(db, FakeCurrentUser.DepartmentAdmin(_seed.Bm.Id));

        var visible = await policy.VisibleStudents().Select(s => s.StudentNumber).OrderBy(n => n).ToListAsync();

        Assert.Equal(["S1", "S2"], visible);                                   // EE bölümündeki S3 yok
        // Danışmanı kim olursa olsun kendi bölümündeki öğrencinin detayı açılır (bölüm başkanı danışmanın gördüğünü görür)
        Assert.Equal(StudentAccessResult.Allowed, await policy.CheckDetailAccessAsync(_seed.S1.Id));
        Assert.Equal(StudentAccessResult.Allowed, await policy.CheckDetailAccessAsync(_seed.S2.Id));
        Assert.Equal(StudentAccessResult.Forbidden, await policy.CheckDetailAccessAsync(_seed.S3.Id));
    }

    [Fact]
    public async Task System_admin_sees_no_student_data()
    {
        await using var db = fixture.CreateContext();
        var policy = Policy(db, FakeCurrentUser.SystemAdmin());

        Assert.Empty(await policy.VisibleStudents().ToListAsync());
        Assert.Equal(StudentAccessResult.Forbidden, await policy.CheckDetailAccessAsync(_seed.S1.Id));
    }

    [Fact]
    public async Task Unknown_student_returns_not_found()
    {
        await using var db = fixture.CreateContext();
        var policy = Policy(db, FakeCurrentUser.Advisor(_seed.Advisor1.Id));

        Assert.Equal(StudentAccessResult.NotFound, await policy.CheckDetailAccessAsync(999_999));
    }

    [Fact]
    public async Task Denied_access_is_audited()
    {
        await using var db = fixture.CreateContext();
        var user = FakeCurrentUser.Advisor(_seed.Advisor1.Id);

        await Policy(db, user).CheckDetailAccessAsync(_seed.S2.Id);

        var log = await db.AuditLogs.SingleAsync(l => l.Action == AuditActions.StudentAccessDenied);
        Assert.Equal(user.UserId, log.UserId);
        Assert.Equal(_seed.S2.Id.ToString(), log.EntityId);
    }

    private static StudentAccessPolicy Policy(AppDbContext db, ICurrentUser user) =>
        new(db, user, new AuditLogger(db, new HttpContextAccessor(), TimeProvider.System));

    private sealed record Seed(Department Bm, Advisor Advisor1, Advisor Advisor2, Student S1, Student S2, Student S3);

    /// <summary>BM bölümü: S1 (danışmanı A1), S2 (danışmanı A2). EE bölümü: S3 (danışmansız).</summary>
    private async Task<Seed> SeedAsync()
    {
        await using var db = fixture.CreateContext();
        var bm = new Department { Code = "BM", Name = "Bilgisayar Mühendisliği", FacultyName = "Mühendislik" };
        var ee = new Department { Code = "EE", Name = "Elektrik-Elektronik Mühendisliği", FacultyName = "Mühendislik" };
        var a1 = TestData.Advisor("A1", bm);
        var a2 = TestData.Advisor("A2", bm);
        var s1 = TestData.Student("S1", bm);
        var s2 = TestData.Student("S2", bm);
        var s3 = TestData.Student("S3", ee);
        db.AddRange(a1, a2, s1, s2, s3);
        db.AdvisorAssignments.AddRange(TestData.Assignment(s1, a1), TestData.Assignment(s2, a2));
        await db.SaveChangesAsync();
        return new Seed(bm, a1, a2, s1, s2, s3);
    }
}

/// <summary>Testlerde "şu an giriş yapmış kullanıcı" yerine geçer.</summary>
public sealed record FakeCurrentUser(
    string? UserId, IReadOnlyList<string> Roles, int? StudentId = null, int? AdvisorId = null, int? DepartmentId = null)
    : ICurrentUser
{
    public static FakeCurrentUser Advisor(int advisorId) => new($"advisor-{advisorId}", [Domain.Roles.Advisor], AdvisorId: advisorId);
    public static FakeCurrentUser Student(int studentId) => new($"student-{studentId}", [Domain.Roles.Student], StudentId: studentId);
    public static FakeCurrentUser DepartmentAdmin(int departmentId) =>
        new("department-admin", [Domain.Roles.DepartmentAdmin], DepartmentId: departmentId);
    public static FakeCurrentUser SystemAdmin() => new("system-admin", [Domain.Roles.SystemAdmin]);
}

/// <summary>Testler için kısa sahte kayıt oluşturucular.</summary>
public static class TestData
{
    /// <summary>
    /// Döneme göre müsaitlik (8.5): verilen haftalık aralıklar, bugünün 2 hafta öncesinden 2 ay sonrasına kadar her
    /// günün düştüğü döneme yazılır (verilen OBİS dönemleri, yoksa ay kuralı). Böylece randevu ufku dönem sınırına
    /// denk gelse de testler aynı programı görür.
    /// </summary>
    public static IEnumerable<AdvisorAvailability> Availability(
        Advisor advisor, IEnumerable<AvailabilityWindow> windows, params Term[] knownTerms)
    {
        var known = knownTerms.Select(t => new TermPeriod(t.AcademicYear, t.Season, t.StartDate, t.EndDate)).ToList();
        var terms = Enumerable.Range(-14, 75)
            .Select(d => AvailabilityTermRules.ForDate(TestClock.Today.AddDays(d), known))
            .Distinct()
            .ToList();
        var list = windows.ToList();
        return terms.SelectMany(term => list.Select(w => new AdvisorAvailability
        {
            AdvisorId = advisor.Id,
            Advisor = advisor.Id == 0 ? advisor : null!,
            AcademicYear = term.AcademicYear,
            Season = term.Season,
            DayOfWeek = w.DayOfWeek,
            StartTime = w.StartTime,
            EndTime = w.EndTime
        })).ToList();
    }

    public static Advisor Advisor(string code, Department department) => new()
    {
        StaffCode = code, Title = "Dr. Öğr. Üyesi", FirstName = "Test", LastName = code, Department = department,
        Email = $"{code}@test.local", LastSyncedAt = DateTime.UtcNow
    };

    public static Student Student(string number, Department department) => new()
    {
        StudentNumber = number, FirstName = "Test", LastName = number, Department = department, ClassYear = 2,
        Status = StudentStatus.Active, Email = $"{number}@test.local", EnrolledOn = new DateOnly(2024, 9, 1),
        Gpa = 2.50m, TotalEcts = 60, LastSyncedAt = DateTime.UtcNow
    };

    public static AdvisorAssignment Assignment(Student student, Advisor advisor) => new()
    {
        Student = student, Advisor = advisor, StartDate = new DateOnly(2024, 9, 1), Source = AssignmentSource.Obis
    };
}
