using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Notifications;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Obis;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>
/// Gece senkronizasyonu (4.2): sistem yöneticisi ekranının yetkisi, elle çalıştırma, hata bildiriminin rol kutusu
/// ve okunmuş eski bildirimlerin silinmesi (rapor 8.6, Senaryo 7).
/// </summary>
[Collection(DatabaseCollection.Name)]
public class SyncAdminApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string SysAdmin = "sistem.admin";
    private const string DeptAdmin = "bolum.admin";
    private const string AdvisorUser = "ayse.kaya";
    private const string StudentUser = "220201034";

    private static readonly DateTimeOffset Now = new(2026, 11, 22, 23, 0, 0, TimeSpan.Zero); // İstanbul 23 Kas 02:00

    private string _sysAdminId = null!;
    private Student _student = null!;
    private Advisor _advisor = null!;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        await using var db = fixture.CreateContext();
        var department = new Department { Code = "BM", Name = "Bilgisayar Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        _advisor = TestData.Advisor("A1", department);
        _student = TestData.Student("S1", department);
        db.AddRange(department, _advisor, _student, TestData.Assignment(_student, _advisor));
        await db.SaveChangesAsync();

        _sysAdminId = (await TestUsers.CreateAsync(fixture.Factory, SysAdmin, Roles.SystemAdmin)).Id;
        await TestUsers.CreateAsync(fixture.Factory, DeptAdmin, Roles.DepartmentAdmin, departmentId: department.Id);
        await TestUsers.CreateAsync(fixture.Factory, AdvisorUser, Roles.Advisor, advisorId: _advisor.Id);
        await TestUsers.CreateAsync(fixture.Factory, StudentUser, Roles.Student, studentId: _student.Id);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [InlineData(StudentUser)]
    [InlineData(AdvisorUser)]
    [InlineData(DeptAdmin)]
    public async Task Only_system_admin_can_use_sync_endpoints(string userName)
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, userName);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/admin/sync")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/admin/sync/runs")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync("/api/admin/sync/run", null)).StatusCode);
        await using var db = fixture.CreateContext();
        Assert.False(await db.SyncRuns.AnyAsync());
    }

    [Fact]
    public async Task Status_and_history_show_runs_newest_first()
    {
        await using (var db = fixture.CreateContext())
        {
            db.SyncRuns.AddRange(
                Run(new DateTime(2026, 11, 20, 23, 0, 0, DateTimeKind.Utc), succeeded: true, SyncTrigger.Scheduled),
                Run(new DateTime(2026, 11, 21, 23, 0, 0, DateTimeKind.Utc), succeeded: false, SyncTrigger.Scheduled, "OBİS verisi doğrulanamadı"));
            await db.SaveChangesAsync();
        }
        var client = await TestUsers.ClientForAsync(fixture.Factory, SysAdmin);

        var status = (await client.GetFromJsonAsync<SyncStatus>("/api/admin/sync", TestUsers.Json))!;
        var runs = (await client.GetFromJsonAsync<PagedResult<SyncRunItem>>("/api/admin/sync/runs?pageSize=1", TestUsers.Json))!;

        Assert.False(status.IsRunning);
        Assert.False(status.ScheduleEnabled);          // testlerde gece görevi kapalı
        Assert.Null(status.NextScheduledAt);
        Assert.Equal(new DateTime(2026, 11, 20, 23, 5, 0, DateTimeKind.Utc), status.LastSucceededAt);
        Assert.False(status.LastSucceeded);            // en son çalışma başarısız
        Assert.Equal(2, runs.TotalCount);
        var last = Assert.Single(runs.Items);
        Assert.False(last.Succeeded);
        Assert.Equal("OBİS verisi doğrulanamadı", last.ErrorMessage);
    }

    [Fact]
    public async Task Manual_run_is_recorded_audited_and_a_second_run_is_rejected()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, SysAdmin);

        var first = await client.PostAsync("/api/admin/sync/run", null);
        var second = await client.PostAsync("/api/admin/sync/run", null);

        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        await WaitUntilIdleAsync(client);

        await using var db = fixture.CreateContext();
        var run = await db.SyncRuns.SingleAsync();
        Assert.True(run.Succeeded, run.ErrorMessage);
        Assert.Equal(SyncTrigger.Manual, run.Trigger);
        Assert.Equal(_sysAdminId, run.TriggeredByUserId);
        Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.Action == AuditActions.SyncTriggered && a.UserId == _sysAdminId));
    }

    [Fact]
    public async Task Failed_sync_notifies_system_admins_once_and_counts_repeats()
    {
        await FailSyncAsync();
        await FailSyncAsync();

        await using (var db = fixture.CreateContext())
        {
            var notification = await db.Notifications.SingleAsync();
            Assert.Equal(Roles.SystemAdmin, notification.RecipientRole);
            Assert.Null(notification.RecipientAdvisorId);
            Assert.Null(notification.RecipientStudentId);
            Assert.Equal(NotificationType.SyncFailed, notification.Type);
            Assert.StartsWith("2 çalışma üst üste başarısız", notification.Body);
            // Ayrıntı (hata mesajı) bildirime girmez; yalnızca çalışma kaydında
            Assert.DoesNotContain("bilinmiyor", notification.Body);
            Assert.Equal(2, await db.SyncRuns.CountAsync(r => !r.Succeeded && r.ErrorMessage!.Contains("ders bilinmiyor")));
        }

        var admin = await TestUsers.ClientForAsync(fixture.Factory, SysAdmin);
        var list = (await admin.GetFromJsonAsync<NotificationList>("/api/notifications", TestUsers.Json))!;
        var item = Assert.Single(list.Items);
        Assert.Equal("/senkronizasyon", item.Link);
        Assert.Equal(1, (await admin.GetFromJsonAsync<NotificationSummary>("/api/notifications/summary", TestUsers.Json))!.UnreadCount);

        // Diğer roller rol kutusunu görmez
        foreach (var user in new[] { StudentUser, AdvisorUser, DeptAdmin })
        {
            var client = await TestUsers.ClientForAsync(fixture.Factory, user);
            Assert.Empty((await client.GetFromJsonAsync<NotificationList>("/api/notifications", TestUsers.Json))!.Items);
            Assert.Equal(0, (await client.GetFromJsonAsync<NotificationSummary>("/api/notifications/summary", TestUsers.Json))!.UnreadCount);
        }

        // Okunduktan sonraki hata yeni bildirim açar
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/notifications/{item.Id}/read", null)).StatusCode);
        await FailSyncAsync();
        await using (var db = fixture.CreateContext())
        {
            Assert.Equal(2, await db.Notifications.CountAsync());
            var newest = await db.Notifications.SingleAsync(n => n.ReadAt == null);
            Assert.StartsWith("Mevcut veri korundu", newest.Body);
        }
    }

    [Fact]
    public async Task Other_roles_cannot_mark_the_role_notification_as_read()
    {
        await FailSyncAsync();
        int id;
        await using (var db = fixture.CreateContext())
        {
            id = (await db.Notifications.SingleAsync()).Id;
        }

        foreach (var user in new[] { StudentUser, AdvisorUser, DeptAdmin })
        {
            var client = await TestUsers.ClientForAsync(fixture.Factory, user);
            await client.PostAsync($"/api/notifications/{id}/read", null);
            await client.PostAsync("/api/notifications/read-all", null);
        }

        await using (var db = fixture.CreateContext())
        {
            Assert.Null((await db.Notifications.SingleAsync()).ReadAt);
        }
    }

    [Fact]
    public async Task Expired_read_notifications_are_deleted_unread_and_recent_are_kept()
    {
        var now = Now.UtcDateTime;
        await using (var db = fixture.CreateContext())
        {
            db.Notifications.AddRange(
                Notification("eski okunmuş", createdDaysAgo: 120, readDaysAgo: 91),
                Notification("yeni okunmuş", createdDaysAgo: 120, readDaysAgo: 89),
                Notification("eski okunmamış", createdDaysAgo: 200, readDaysAgo: null));
            await db.SaveChangesAsync();
        }

        await using (var db = fixture.CreateContext())
        {
            Assert.Equal(1, await NotificationRetention.DeleteExpiredAsync(db, now, NotificationRules.DefaultRetentionDays, CancellationToken.None));
        }

        await using (var db = fixture.CreateContext())
        {
            Assert.Equal(["eski okunmamış", "yeni okunmuş"], await db.Notifications.Select(n => n.Title).OrderBy(t => t).ToListAsync());
        }

        Notification Notification(string title, int createdDaysAgo, int? readDaysAgo) => new()
        {
            RecipientStudentId = _student.Id, RelatedStudentId = _student.Id, Type = NotificationType.DocumentReviewed,
            Title = title, Body = "-", Link = "/belgelerim",
            CreatedAt = now.AddDays(-createdDaysAgo), UpdatedAt = now.AddDays(-createdDaysAgo),
            ReadAt = readDaysAgo is { } d ? now.AddDays(-d) : null
        };
    }

    /// <summary>Tanımsız derse kayıt içeren veriyle senkronizasyon: doğrulayıcı reddeder.</summary>
    private async Task FailSyncAsync()
    {
        await using var db = fixture.CreateContext();
        var clock = AppClock.Turkey(new FixedTimeProvider(Now));
        var snapshot = new ObisSnapshot(
            [new("BM", "Bilgisayar Mühendisliği", "Mühendislik Fakültesi")], [], [], [], [], [],
            [new("S1", "YOK1", "2026-2027", TermSeason.Fall, null, EnrollmentStatus.Enrolled, 1, 0, 4)], []);
        var service = new ObisSyncService(
            db, new StubObisDataSource(snapshot), TestAlertEvaluator.Create(db, new FixedTimeProvider(Now)), clock,
            Options.Create(new ObisOptions { Source = "Test" }), new Notifier(db, clock), NullLogger<ObisSyncService>.Instance);
        var result = await service.RunAsync(SyncTrigger.Scheduled);
        Assert.False(result.Succeeded);
    }

    private static async Task WaitUntilIdleAsync(HttpClient client)
    {
        var deadline = DateTime.UtcNow.AddSeconds(90);
        while (DateTime.UtcNow < deadline)
        {
            var status = (await client.GetFromJsonAsync<SyncStatus>("/api/admin/sync", TestUsers.Json))!;
            if (!status.IsRunning)
            {
                return;
            }
            await Task.Delay(250);
        }
        Assert.Fail("Senkronizasyon 90 saniyede bitmedi.");
    }

    private static SyncRun Run(DateTime startedAt, bool succeeded, SyncTrigger trigger, string? error = null) => new()
    {
        Source = "Test", StartedAt = startedAt, FinishedAt = startedAt.AddMinutes(5), Succeeded = succeeded, Trigger = trigger,
        ErrorMessage = error
    };

    private sealed class StubObisDataSource(ObisSnapshot snapshot) : IObisDataSource
    {
        public Task<ObisSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default) => Task.FromResult(snapshot);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
