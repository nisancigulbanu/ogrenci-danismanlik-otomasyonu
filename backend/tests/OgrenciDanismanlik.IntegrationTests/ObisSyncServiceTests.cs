using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Notifications;
using OgrenciDanismanlik.Application.Alerts;
using OgrenciDanismanlik.Application.Terms;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Domain.Entities;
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
        Assert.Equal(0, result.Updated);                                  // yeni kayıtlar ayrıca "güncellendi" sayılmaz
        await using var db = fixture.CreateContext();
        Assert.Equal(2, await db.Students.CountAsync());
        Assert.Equal(2, await db.Advisors.CountAsync());
        Assert.Equal(2, await db.StudentTermResults.CountAsync());
        // Bu dönem kayıtlı AKTS OBİS'ten toplam olarak gelir (ders listesi alınmaz, 5.9)
        Assert.Equal(30, (await db.Students.SingleAsync(s => s.StudentNumber == "S1")).CurrentTermEcts);
        Assert.Equal(2, await db.AdvisorAssignments.CountAsync(a => a.EndDate == null && a.Source == AssignmentSource.Obis));

        var run = await db.SyncRuns.SingleAsync();
        Assert.True(run.Succeeded);
        Assert.Equal(result.Inserted, run.Inserted);
    }

    [Fact]
    public async Task Academic_status_fields_and_department_head_are_synced_and_updated()
    {
        var snapshot = BaseSnapshot();
        snapshot = snapshot with
        {
            Departments = [snapshot.Departments[0] with { HeadStaffCode = "A2" }],
            Students =
            [
                snapshot.Students[0] with
                {
                    Status = StudentStatus.Erasmus, EducationType = EducationType.Evening, CanGraduate = true,
                    HasDisciplinaryPenalty = true, ExceedsNormalDuration = true
                },
                snapshot.Students[1]
            ]
        };

        Assert.True((await RunSyncAsync(snapshot)).Succeeded);

        await using (var db = fixture.CreateContext())
        {
            var s1 = await db.Students.SingleAsync(s => s.StudentNumber == "S1");
            Assert.Equal(
                (StudentStatus.Erasmus, EducationType.Evening, true, true, true),
                (s1.Status, s1.EducationType, s1.CanGraduate, s1.HasDisciplinaryPenalty, s1.ExceedsNormalDuration));
            var department = await db.Departments.Include(d => d.HeadAdvisor).SingleAsync();
            Assert.Equal("A2", department.HeadAdvisor!.StaffCode);
        }

        // OBİS'te başkan kalkar ve öğrencinin durumu değişirse yereldeki de güncellenir
        Assert.True((await RunSyncAsync(BaseSnapshot())).Succeeded);

        await using (var db = fixture.CreateContext())
        {
            var s1 = await db.Students.SingleAsync(s => s.StudentNumber == "S1");
            Assert.Equal(
                (StudentStatus.Active, EducationType.Day, false, false, false),
                (s1.Status, s1.EducationType, s1.CanGraduate, s1.HasDisciplinaryPenalty, s1.ExceedsNormalDuration));
            Assert.Null((await db.Departments.SingleAsync()).HeadAdvisorId);
        }
    }

    [Fact]
    public async Task Invalid_department_code_stops_sync_before_any_write()
    {
        var snapshot = BaseSnapshot();
        snapshot = snapshot with
        {
            Departments = [snapshot.Departments[0] with { Code = "BM" }],
            Advisors = snapshot.Advisors.Select(a => a with { DepartmentCode = "BM" }).ToList(),
            Students = snapshot.Students.Select(s => s with { DepartmentCode = "BM" }).ToList()
        };

        var result = await RunSyncAsync(snapshot);

        Assert.False(result.Succeeded);
        Assert.Contains("bölüm kodu 6 haneli değil", result.ErrorMessage);
        await using var db = fixture.CreateContext();
        Assert.Equal(0, await db.Departments.CountAsync());
    }

    [Theory]
    [InlineData(StudentStatus.TransferredOut)]
    [InlineData(StudentStatus.Withdrawn)]
    [InlineData(StudentStatus.Graduated)]
    public async Task Assignment_is_closed_when_student_leaves_the_department_even_if_manual(StudentStatus leftStatus)
    {
        await RunSyncAsync(BaseSnapshot());
        await using (var db = fixture.CreateContext())
        {
            // S2'nin ataması 6.2 öncesinde elle yapılmış olsun: bölümden ayrılınca o da kapanır
            await db.AdvisorAssignments.Where(a => a.Student.StudentNumber == "S2")
                .ExecuteUpdateAsync(u => u.SetProperty(a => a.Source, AssignmentSource.Manual));
        }
        var snapshot = BaseSnapshot();
        snapshot = snapshot with
        {
            // Öğrenci OBİS'te kalır ama durumu değişir ve OBİS'teki danışmanı kalkar
            Students = snapshot.Students.Select(s => s.StudentNumber == "S2" ? s with { Status = leftStatus } : s).ToList(),
            AdvisorAssignments = snapshot.AdvisorAssignments.Where(a => a.StudentNumber != "S2").ToList()
        };

        Assert.True((await RunSyncAsync(snapshot)).Succeeded);

        await using var check = fixture.CreateContext();
        var s2 = await check.Students.Include(s => s.AdvisorAssignments).SingleAsync(s => s.StudentNumber == "S2");
        Assert.True(s2.IsActive);                                          // kayıt duruyor, yalnızca durumu değişti
        Assert.Equal(leftStatus, s2.Status);
        Assert.All(s2.AdvisorAssignments, a => Assert.NotNull(a.EndDate));
        // Değişim programındaki öğrencinin (S1 değil; kuralın tersi) ataması etkilenmez
        Assert.Equal(1, await check.AdvisorAssignments.CountAsync(a => a.Student.StudentNumber == "S1" && a.EndDate == null));
    }

    [Fact]
    public async Task Graduate_first_seen_with_last_advisor_gets_a_closed_period_for_the_archive()
    {
        var snapshot = BaseSnapshot();
        snapshot = snapshot with
        {
            // Öğrenci ilk kez mezun olarak geliyor; son danışmanı kapalı dönem olarak bildiriliyor (Arşiv, madde 2)
            Students = snapshot.Students.Select(s => s.StudentNumber == "S2" ? s with { Status = StudentStatus.Graduated } : s).ToList(),
            AdvisorAssignments = snapshot.AdvisorAssignments
                .Select(a => a.StudentNumber == "S2" ? a with { EndDate = new DateOnly(2026, 7, 1) } : a).ToList()
        };

        Assert.True((await RunSyncAsync(snapshot)).Succeeded);
        Assert.True((await RunSyncAsync(snapshot)).Succeeded);                 // ikinci çalıştırma kopya eklemez

        await using var check = fixture.CreateContext();
        var period = await check.AdvisorAssignments.Include(a => a.Student).SingleAsync(a => a.Student.StudentNumber == "S2");
        Assert.Equal(new DateOnly(2026, 7, 1), period.EndDate);
        Assert.Null(period.Student.ObisAdvisorId);                            // aktif OBİS danışmanı yok
        Assert.Equal(1, await check.AdvisorAssignments.CountAsync(a => a.Student.StudentNumber == "S1" && a.EndDate == null));
    }

    [Fact]
    public async Task Exchange_and_suspended_students_keep_their_advisor()
    {
        await RunSyncAsync(BaseSnapshot());
        var snapshot = BaseSnapshot();
        snapshot = snapshot with
        {
            Students = snapshot.Students.Select(s => s with
            {
                Status = s.StudentNumber == "S1" ? StudentStatus.Erasmus : StudentStatus.DisciplinarySuspension
            }).ToList()
        };

        Assert.True((await RunSyncAsync(snapshot)).Succeeded);

        await using var db = fixture.CreateContext();
        Assert.Equal(2, await db.AdvisorAssignments.CountAsync(a => a.EndDate == null));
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
    public async Task Obis_advisor_is_stored_on_student()
    {
        var snapshot = BaseSnapshot();
        snapshot = snapshot with { AdvisorAssignments = snapshot.AdvisorAssignments.Where(a => a.StudentNumber != "S2").ToList() };

        await RunSyncAsync(snapshot);

        await using var db = fixture.CreateContext();
        var students = await db.Students.Include(s => s.ObisAdvisor).OrderBy(s => s.StudentNumber).ToListAsync();
        Assert.Equal("A1", students[0].ObisAdvisor!.StaffCode);
        Assert.Null(students[1].ObisAdvisorId);                           // OBİS'te danışmanı yok
    }

    [Fact]
    public async Task Old_manual_assignment_is_replaced_by_obis_advisor()
    {
        // 6.2: atamalar yalnızca OBİS'ten gelir; önceden elle yapılmış atama korunmaz
        await RunSyncAsync(BaseSnapshot());
        await ManuallyReassignAsync("S1", "A2");

        // OBİS hâlâ A1 diyor: elle atama kapatılır, OBİS'teki danışman yeniden atanır
        var result = await RunSyncAsync(BaseSnapshot());

        Assert.True(result.Succeeded);
        await using var db = fixture.CreateContext();
        var history = await db.AdvisorAssignments.Include(a => a.Advisor)
            .Where(a => a.Student.StudentNumber == "S1").OrderBy(a => a.Id).ToListAsync();
        Assert.Equal(3, history.Count);                                   // geçmiş silinmez
        var manual = history.Single(a => a.Source == AssignmentSource.Manual);
        Assert.Equal("A2", manual.Advisor.StaffCode);
        Assert.NotNull(manual.EndDate);                                   // elle atama kapandı
        var active = history.Single(a => a.EndDate == null);
        Assert.Equal("A1", active.Advisor.StaffCode);
        Assert.Equal(AssignmentSource.Obis, active.Source);
    }

    [Fact]
    public async Task Old_manual_assignment_matching_obis_is_left_as_is()
    {
        await RunSyncAsync(BaseSnapshot());
        await ManuallyReassignAsync("S1", "A2");
        var snapshot = BaseSnapshot();
        snapshot = snapshot with
        {
            AdvisorAssignments = snapshot.AdvisorAssignments.Select(a => a with { StaffCode = "A2", StartDate = new DateOnly(2026, 11, 1) }).ToList()
        };

        await RunSyncAsync(snapshot);

        await using var db = fixture.CreateContext();
        var s2Active = await db.AdvisorAssignments.Include(a => a.Advisor).SingleAsync(a => a.Student.StudentNumber == "S2" && a.EndDate == null);
        Assert.Equal("A2", s2Active.Advisor.StaffCode);                   // OBİS kaynaklı atama güncellendi
        Assert.Equal(AssignmentSource.Obis, s2Active.Source);
        // OBİS'teki danışman zaten aynıysa yeni kayıt açılmaz
        Assert.Equal(2, await db.AdvisorAssignments.CountAsync(a => a.Student.StudentNumber == "S1"));
    }

    [Fact]
    public async Task Successful_sync_evaluates_alert_rules()
    {
        // S1: GANO 1.84 (< 2.00) → GANO uyarısı; S2: GANO 3.10 → uyarı yok
        await RunSyncAsync(BaseSnapshot());

        await using var db = fixture.CreateContext();
        var types = await db.Alerts.Where(a => a.Student.StudentNumber == "S1").Select(a => a.Type).ToListAsync();
        Assert.Equal([AlertType.LowGpa], types);
        Assert.False(await db.Alerts.AnyAsync(a => a.Student.StudentNumber == "S2"));
    }

    [Fact]
    public async Task Failed_sync_keeps_existing_data_and_records_failure()
    {
        await RunSyncAsync(BaseSnapshot());
        var snapshot = BaseSnapshot();
        snapshot = snapshot with
        {
            // Öğrenci adı değişti ama veride tanımsız bir döneme ait sonuç var -> tüm senkronizasyon geri alınmalı
            Students = snapshot.Students.Select(s => s.StudentNumber == "S1" ? s with { LastName = "Değişti" } : s).ToList(),
            TermResults = [.. snapshot.TermResults, new("S1", "2039-2040", TermSeason.Fall, 2.00m, 30)]
        };

        var result = await RunSyncAsync(snapshot);

        Assert.False(result.Succeeded);
        // Doğrulayıcı yazmadan önce yakalar; mesaj kural ve sayı söyler, kayıt anahtarı (öğrenci no, dönem) içermez
        Assert.Contains("Dönem sonucu: 1 kayıtta dönem bilinmiyor", result.ErrorMessage);
        Assert.DoesNotContain("2039", result.ErrorMessage);
        Assert.DoesNotContain("S1", result.ErrorMessage);
        await using var db = fixture.CreateContext();
        Assert.Equal("Yılmaz", (await db.Students.SingleAsync(s => s.StudentNumber == "S1")).LastName);
        var lastRun = await db.SyncRuns.OrderByDescending(r => r.Id).FirstAsync();
        Assert.False(lastRun.Succeeded);
        Assert.NotNull(lastRun.ErrorMessage);
    }

    [Fact]
    public async Task Term_result_removed_in_source_is_removed()
    {
        await RunSyncAsync(BaseSnapshot());
        var snapshot = BaseSnapshot();
        snapshot = snapshot with { TermResults = snapshot.TermResults.Where(r => r.StudentNumber != "S1").ToList() };

        await RunSyncAsync(snapshot);

        await using var db = fixture.CreateContext();
        Assert.False(await db.StudentTermResults.AnyAsync(r => r.Student.StudentNumber == "S1"));
        Assert.True(await db.StudentTermResults.AnyAsync(r => r.Student.StudentNumber == "S2"));
    }

    /// <summary>6.2 öncesinde bölüm yetkilisinin elle yaptığı atamayı taklit eder (eski atamayı kapat, Manual atama aç).</summary>
    private async Task ManuallyReassignAsync(string studentNumber, string staffCode)
    {
        await using var db = fixture.CreateContext();
        var student = await db.Students.SingleAsync(s => s.StudentNumber == studentNumber);
        var advisor = await db.Advisors.SingleAsync(a => a.StaffCode == staffCode);
        var active = await db.AdvisorAssignments.SingleAsync(a => a.StudentId == student.Id && a.EndDate == null);
        active.EndDate = new DateOnly(2026, 11, 10);
        await db.SaveChangesAsync();
        db.AdvisorAssignments.Add(new AdvisorAssignment
        {
            StudentId = student.Id, AdvisorId = advisor.Id, StartDate = new DateOnly(2026, 11, 10), Source = AssignmentSource.Manual
        });
        await db.SaveChangesAsync();
    }

    private async Task<ObisSyncResult> RunSyncAsync(ObisSnapshot snapshot)
    {
        await using var db = fixture.CreateContext();
        var clock = new FixedTimeProvider(Now);
        var service = new ObisSyncService(
            db, new StubObisDataSource(snapshot), TestAlertEvaluator.Create(db, clock), AppClock.Turkey(clock),
            Options.Create(new ObisOptions { Source = "Test" }), new Notifier(db, AppClock.Turkey(clock)), NullLogger<ObisSyncService>.Instance);
        return await service.RunAsync();
    }

    private static ObisSnapshot BaseSnapshot() => new(
        Departments: [new("331100", "Bilgisayar Mühendisliği", "Mühendislik Fakültesi")],
        Advisors:
        [
            new("A1", "Dr. Öğr. Üyesi", "Ayşe", "Kaya", "331100", "a1@test.local"),
            new("A2", "Doç. Dr.", "Ali", "Demir", "331100", "a2@test.local")
        ],
        Students:
        [
            new("S1", "Mehmet", "Yılmaz", "331100", 3, StudentStatus.Active, "s1@test.local", new DateOnly(2024, 9, 1), 1.84m, 120,
                CurrentTermEcts: 30),
            new("S2", "Zeynep", "Arslan", "331100", 2, StudentStatus.Active, "s2@test.local", new DateOnly(2025, 9, 1), 3.10m, 60,
                CurrentTermEcts: 24)
        ],
        Terms:
        [
            new("2025-2026", TermSeason.Spring, new DateOnly(2026, 2, 16), new DateOnly(2026, 6, 20)),
            new("2026-2027", TermSeason.Fall, new DateOnly(2026, 9, 15), new DateOnly(2027, 1, 20))
        ],
        TermResults:
        [
            new("S1", "2025-2026", TermSeason.Spring, 1.70m, 24),
            new("S2", "2025-2026", TermSeason.Spring, 3.20m, 30)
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
