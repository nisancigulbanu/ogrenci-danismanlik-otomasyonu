using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Obis;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.IntegrationTests;

[Collection(DatabaseCollection.Name)]
public class ObisSyncServiceTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 11, 17, 3, 0, 0, TimeSpan.Zero);

    public Task InitializeAsync() => fixture.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task First_sync_inserts_all_records()
    {
        var result = await RunSyncAsync(BaseSnapshot());

        Assert.True(result.Succeeded);
        await using var db = fixture.CreateContext();
        Assert.Equal(2, await db.Students.CountAsync());
        Assert.Equal(2, await db.Advisors.CountAsync());
        Assert.Equal(2, await db.StudentCourseEnrollments.CountAsync());
        Assert.Equal(2, await db.AdvisorAssignments.CountAsync(a => a.EndDate == null && a.Source == AssignmentSource.Obis));

        var run = await db.SyncRuns.SingleAsync();
        Assert.True(run.Succeeded);
        Assert.Equal(result.Inserted, run.Inserted);
    }

    [Fact]
    public async Task Running_twice_with_same_data_creates_no_duplicates()
    {
        await RunSyncAsync(BaseSnapshot());

        var second = await RunSyncAsync(BaseSnapshot());

        Assert.True(second.Succeeded);
        Assert.Equal(0, second.Inserted);
        Assert.Equal(0, second.Updated);
        await using var db = fixture.CreateContext();
        Assert.Equal(2, await db.Students.CountAsync());
        Assert.Equal(2, await db.AdvisorAssignments.CountAsync());
    }

    [Fact]
    public async Task Student_missing_from_source_is_deactivated_and_assignment_closed()
    {
        await RunSyncAsync(BaseSnapshot());
        var snapshot = BaseSnapshot();
        snapshot = snapshot with
        {
            Students = snapshot.Students.Where(s => s.StudentNumber != "S2").ToList(),
            TermResults = snapshot.TermResults.Where(r => r.StudentNumber != "S2").ToList(),
            Enrollments = snapshot.Enrollments.Where(e => e.StudentNumber != "S2").ToList(),
            AdvisorAssignments = snapshot.AdvisorAssignments.Where(a => a.StudentNumber != "S2").ToList()
        };

        var result = await RunSyncAsync(snapshot);

        Assert.True(result.Succeeded);
        Assert.Equal(1, result.Deactivated);
        await using var db = fixture.CreateContext();
        var student = await db.Students.Include(s => s.AdvisorAssignments).SingleAsync(s => s.StudentNumber == "S2");
        Assert.False(student.IsActive);                                   // silinmedi, pasife alındı
        Assert.All(student.AdvisorAssignments, a => Assert.NotNull(a.EndDate));
    }

    [Fact]
    public async Task Advisor_change_closes_old_assignment_and_opens_new_one()
    {
        await RunSyncAsync(BaseSnapshot());
        var snapshot = BaseSnapshot();
        snapshot = snapshot with
        {
            AdvisorAssignments = snapshot.AdvisorAssignments
                .Select(a => a.StudentNumber == "S1" ? a with { StaffCode = "A2", StartDate = new DateOnly(2026, 11, 1) } : a)
                .ToList()
        };

        await RunSyncAsync(snapshot);

        await using var db = fixture.CreateContext();
        var history = await db.AdvisorAssignments.Include(a => a.Advisor)
            .Where(a => a.Student.StudentNumber == "S1").OrderBy(a => a.StartDate).ToListAsync();
        Assert.Equal(2, history.Count);
        Assert.Equal("A1", history[0].Advisor.StaffCode);
        Assert.Equal(new DateOnly(2026, 11, 1), history[0].EndDate);      // eski atama kapatıldı, geçmiş korundu
        Assert.Equal("A2", history[1].Advisor.StaffCode);
        Assert.Null(history[1].EndDate);
    }

    [Fact]
    public async Task Failed_sync_keeps_existing_data_and_records_failure()
    {
        await RunSyncAsync(BaseSnapshot());
        var snapshot = BaseSnapshot();
        snapshot = snapshot with
        {
            // Öğrenci adı değişti ama veride tanımsız bir derse kayıt var -> tüm senkronizasyon geri alınmalı
            Students = snapshot.Students.Select(s => s.StudentNumber == "S1" ? s with { LastName = "Değişti" } : s).ToList(),
            Enrollments = [.. snapshot.Enrollments, new("S1", "YOK999", "2026-2027", TermSeason.Fall, null, EnrollmentStatus.Enrolled, 1, 0, 4)]
        };

        var result = await RunSyncAsync(snapshot);

        Assert.False(result.Succeeded);
        Assert.Contains("YOK999", result.ErrorMessage);
        await using var db = fixture.CreateContext();
        Assert.Equal("Yılmaz", (await db.Students.SingleAsync(s => s.StudentNumber == "S1")).LastName);
        var lastRun = await db.SyncRuns.OrderByDescending(r => r.Id).FirstAsync();
        Assert.False(lastRun.Succeeded);
        Assert.NotNull(lastRun.ErrorMessage);
    }

    [Fact]
    public async Task Course_dropped_in_source_is_removed()
    {
        await RunSyncAsync(BaseSnapshot());
        var snapshot = BaseSnapshot();
        snapshot = snapshot with { Enrollments = snapshot.Enrollments.Where(e => e.StudentNumber != "S1").ToList() };

        await RunSyncAsync(snapshot);

        await using var db = fixture.CreateContext();
        Assert.False(await db.StudentCourseEnrollments.AnyAsync(e => e.Student.StudentNumber == "S1"));
        Assert.True(await db.StudentCourseEnrollments.AnyAsync(e => e.Student.StudentNumber == "S2"));
    }

    private async Task<ObisSyncResult> RunSyncAsync(ObisSnapshot snapshot)
    {
        await using var db = fixture.CreateContext();
        var service = new ObisSyncService(
            db, new StubObisDataSource(snapshot), new FixedTimeProvider(Now),
            Options.Create(new ObisOptions { Source = "Test" }), NullLogger<ObisSyncService>.Instance);
        return await service.RunAsync();
    }

    private static ObisSnapshot BaseSnapshot() => new(
        Departments: [new("BM", "Bilgisayar Mühendisliği", "Mühendislik Fakültesi")],
        Advisors:
        [
            new("A1", "Dr. Öğr. Üyesi", "Ayşe", "Kaya", "BM", "a1@test.local"),
            new("A2", "Doç. Dr.", "Ali", "Demir", "BM", "a2@test.local")
        ],
        Students:
        [
            new("S1", "Mehmet", "Yılmaz", "BM", 3, StudentStatus.Active, "s1@test.local", new DateOnly(2024, 9, 1), 1.84m, 120),
            new("S2", "Zeynep", "Arslan", "BM", 2, StudentStatus.Active, "s2@test.local", new DateOnly(2025, 9, 1), 3.10m, 60)
        ],
        Terms: [new("2026-2027", TermSeason.Fall, new DateOnly(2026, 9, 15), new DateOnly(2027, 1, 20))],
        Courses: [new("BM305", "Veritabanı Yönetim Sistemleri", 4, 6)],
        TermResults: [],
        Enrollments:
        [
            new("S1", "BM305", "2026-2027", TermSeason.Fall, null, EnrollmentStatus.Enrolled, 2, 3, 4),
            new("S2", "BM305", "2026-2027", TermSeason.Fall, null, EnrollmentStatus.Enrolled, 1, 0, 4)
        ],
        AdvisorAssignments:
        [
            new("S1", "A1", new DateOnly(2024, 9, 1)),
            new("S2", "A1", new DateOnly(2025, 9, 1))
        ]);

    private sealed class StubObisDataSource(ObisSnapshot snapshot) : IObisDataSource
    {
        public Task<ObisSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default) => Task.FromResult(snapshot);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
