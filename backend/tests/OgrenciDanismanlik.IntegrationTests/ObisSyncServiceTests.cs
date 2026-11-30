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
        Assert.Equal(2, await db.StudentCourseEnrollments.CountAsync());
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
            // S2'nin ataması elle yapılmış olsun: normalde senkronizasyon elle atamaya dokunmaz
            await db.AdvisorAssignments.Where(a => a.Student.StudentNumber == "S2")
                .ExecuteUpdateAsync(u => u.SetProperty(a => a.Source, AssignmentSource.Manual));
        }
        var snapshot = BaseSnapshot();
        snapshot = snapshot with
        {
            // Öğrenci OBİS'te kalır ama durumu değişir ve OBİS'teki danışmanı kalkar
            Students = snapshot.Students.Select(s => s.StudentNumber == "S2" ? s with { Status = leftStatus } : s).ToList(),
            Enrollments = snapshot.Enrollments.Where(e => e.StudentNumber != "S2").ToList(),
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
    public async Task Manual_assignment_is_kept_when_obis_differs()
    {
        await RunSyncAsync(BaseSnapshot());
        await ManuallyReassignAsync("S1", "A2");

        // OBİS hâlâ A1 diyor: elle atama kazanır, yalnızca OBİS'teki danışman kaydedilir
        var result = await RunSyncAsync(BaseSnapshot());

        Assert.True(result.Succeeded);
        await using var db = fixture.CreateContext();
        var active = await db.AdvisorAssignments.Include(a => a.Advisor).SingleAsync(a => a.Student.StudentNumber == "S1" && a.EndDate == null);
        Assert.Equal("A2", active.Advisor.StaffCode);
        Assert.Equal(AssignmentSource.Manual, active.Source);
        Assert.Equal(2, await db.AdvisorAssignments.CountAsync(a => a.Student.StudentNumber == "S1"));
        var s1 = await db.Students.Include(s => s.ObisAdvisor).SingleAsync(s => s.StudentNumber == "S1");
        Assert.Equal("A1", s1.ObisAdvisor!.StaffCode);                   // uyuşmazlık listesi buradan hesaplanır
    }

    [Fact]
    public async Task Obis_sourced_assignment_still_follows_obis_next_to_manual_one()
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
        var s1Active = await db.AdvisorAssignments.SingleAsync(a => a.Student.StudentNumber == "S1" && a.EndDate == null);
        Assert.Equal(AssignmentSource.Manual, s1Active.Source);           // elle atama aynen kaldı (OBİS ile artık aynı)
    }

    [Fact]
    public async Task Successful_sync_evaluates_alert_rules()
    {
        // S1: GANO 1.84 (< 2.00) ve BM305'te 3/4 hafta devamsızlık; dersi 2. kez alıyor (varsayılan eşik 3. alış)
        await RunSyncAsync(BaseSnapshot());

        await using var db = fixture.CreateContext();
        var types = (await db.Alerts.Where(a => a.Student.StudentNumber == "S1").Select(a => a.Type).ToListAsync()).Order();
        Assert.Equal([AlertType.LowGpa, AlertType.AbsenceNearLimit], types);
        Assert.False(await db.Alerts.AnyAsync(a => a.Student.StudentNumber == "S2"));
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
        // Doğrulayıcı yazmadan önce yakalar; mesaj kural ve sayı söyler, kayıt anahtarı (öğrenci no, ders kodu) içermez
        Assert.Contains("Ders kaydı: 1 kayıtta ders bilinmiyor", result.ErrorMessage);
        Assert.DoesNotContain("YOK999", result.ErrorMessage);
        Assert.DoesNotContain("S1", result.ErrorMessage);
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

    /// <summary>Bölüm yetkilisinin elle yaptığı atamayı taklit eder (eski atamayı kapat, Manual atama aç).</summary>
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
            new("S1", "Mehmet", "Yılmaz", "331100", 3, StudentStatus.Active, "s1@test.local", new DateOnly(2024, 9, 1), 1.84m, 120),
            new("S2", "Zeynep", "Arslan", "331100", 2, StudentStatus.Active, "s2@test.local", new DateOnly(2025, 9, 1), 3.10m, 60)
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
