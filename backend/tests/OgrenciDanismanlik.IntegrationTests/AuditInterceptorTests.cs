using OgrenciDanismanlik.Application.Alerts;
using OgrenciDanismanlik.Application.Terms;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Notifications;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Auditing;
using OgrenciDanismanlik.Infrastructure.Obis;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>Kayıt değişikliklerinin otomatik audit log'a yazılması (rapor F14).</summary>
[Collection(DatabaseCollection.Name)]
public class AuditInterceptorTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private static readonly FakeCurrentUser Admin = FakeCurrentUser.DepartmentAdmin(1);

    public Task InitializeAsync() => fixture.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task User_changes_to_audited_entities_are_logged_with_details()
    {
        await using var db = AuditedContext(Admin);
        var (student, advisor) = await SeedStudentAndAdvisorAsync(db);

        var assignment = TestData.Assignment(student, advisor);
        db.AdvisorAssignments.Add(assignment);
        await db.SaveChangesAsync();

        assignment.EndDate = new DateOnly(2026, 11, 1);
        await db.SaveChangesAsync();

        var logs = await db.AuditLogs.Where(l => l.EntityType == nameof(AdvisorAssignment)).OrderBy(l => l.Id).ToListAsync();
        Assert.Equal([AuditActions.Created, AuditActions.Updated], logs.Select(l => l.Action));
        Assert.All(logs, l => Assert.Equal(Admin.UserId, l.UserId));
        Assert.All(logs, l => Assert.Equal(assignment.Id.ToString(), l.EntityId));   // eklemede de gerçek Id yazılır
        Assert.Contains("AdvisorId", logs[0].Details);
        Assert.Contains("EndDate", logs[1].Details);                                     // güncellemede yalnızca değişen alan
        Assert.DoesNotContain("AdvisorId", logs[1].Details);
    }

    [Fact]
    public async Task Changes_without_logged_in_user_are_not_logged()
    {
        await using var db = AuditedContext(new FakeCurrentUser(null, []));
        var (student, advisor) = await SeedStudentAndAdvisorAsync(db);

        db.AdvisorAssignments.Add(TestData.Assignment(student, advisor));
        await db.SaveChangesAsync();

        Assert.False(await db.AuditLogs.AnyAsync());
    }

    [Fact]
    public async Task Obis_sync_changes_are_not_logged_one_by_one()
    {
        await using var db = AuditedContext(Admin);
        var snapshot = new ObisSnapshot(
            Departments: [new("331100", "Bilgisayar Mühendisliği", "Mühendislik")],
            Advisors: [new("A1", "Dr. Öğr. Üyesi", "Ayşe", "Kaya", "331100", "a1@test.local")],
            Students: [new("S1", "Mehmet", "Yılmaz", "331100", 3, StudentStatus.Active, "s1@test.local", new DateOnly(2024, 9, 1), 1.84m, 120)],
            Terms: [], Courses: [], TermResults: [], Enrollments: [],
            AdvisorAssignments: [new("S1", "A1", new DateOnly(2024, 9, 1))]);
        var sync = new ObisSyncService(db, new StubSource(snapshot), TestAlertEvaluator.Create(db, TimeProvider.System), AppClock.Turkey(TimeProvider.System),
            Options.Create(new ObisOptions { Source = "Test" }), new Notifier(db, AppClock.Turkey(TimeProvider.System)), NullLogger<ObisSyncService>.Instance);

        var result = await sync.RunAsync();

        Assert.True(result.Succeeded);
        Assert.False(await db.AuditLogs.AnyAsync());           // özet SyncRuns'ta
        Assert.False(db.SuppressEntityAudit);                  // senkronizasyondan sonra loglama yeniden açık
    }

    private AppDbContext AuditedContext(ICurrentUser user) => new(
        new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(fixture.ConnectionString)
            .AddInterceptors(new AuditSaveChangesInterceptor(user, new HttpContextAccessor(), TimeProvider.System))
            .Options);

    private static async Task<(Student, Advisor)> SeedStudentAndAdvisorAsync(AppDbContext db)
    {
        var department = new Department { Code = "BM", Name = "Bilgisayar Mühendisliği", FacultyName = "Mühendislik" };
        var student = TestData.Student("S1", department);
        var advisor = TestData.Advisor("A1", department);
        db.AddRange(student, advisor);
        await db.SaveChangesAsync();
        return (student, advisor);
    }

    private sealed class StubSource(ObisSnapshot snapshot) : IObisDataSource
    {
        public Task<ObisSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default) => Task.FromResult(snapshot);
    }
}
