using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Obis;
using OgrenciDanismanlik.Infrastructure.Obis.Http;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>
/// Geliştirmede ilk açılış (10.1): boş veritabanında API açılınca okulun verisi gelir ve örnek görüşme, randevu, belge ve
/// bildirimler okulun danışman ve öğrencilerine yazılır. Okulun cevapları <see cref="SchoolApiStub"/>'tan gelir.
/// </summary>
[Collection(DatabaseCollection.Name)]
public class DemoDataSeederTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    public Task InitializeAsync() => fixture.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task First_start_writes_sample_records_for_the_school_advisors()
    {
        await StartAsync(School);

        await using var db = fixture.CreateContext();
        var advisor = await db.Advisors.SingleAsync(a => a.Email == SchoolApiStub.AdvisorEmail);
        var head = await db.Advisors.SingleAsync(a => a.Email == SchoolApiStub.HeadEmail);
        var elif = await db.Students.SingleAsync(s => s.StudentNumber == SchoolApiStub.StudentNumber);

        foreach (var id in new[] { advisor.Id, head.Id })
        {
            Assert.True(await db.MeetingNotes.AnyAsync(n => n.AdvisorId == id));
            Assert.True(await db.AdvisorAvailabilities.AnyAsync(a => a.AdvisorId == id));
            Assert.True(await db.Appointments.AnyAsync(a => a.AdvisorId == id && a.Status == AppointmentStatus.Pending));
            Assert.True(await db.DocumentCategories.AnyAsync(c => c.AdvisorId == id));
            Assert.True(await db.Notifications.AnyAsync(n => n.RecipientAdvisorId == id));
        }

        // Hızlı girişteki öğrencinin ekranları dolu: paylaşılan not, saat önerisi, belge, bildirim
        Assert.True(await db.MeetingNotes.CountAsync(n => n.StudentId == elif.Id && n.IsSharedWithStudent) >= 2);
        Assert.True(await db.Appointments.AnyAsync(a => a.StudentId == elif.Id && a.Status == AppointmentStatus.Proposed));
        Assert.True(await db.Documents.AnyAsync(d => d.StudentId == elif.Id));
        Assert.True(await db.Notifications.AnyAsync(n => n.RecipientStudentId == elif.Id));

        // Notlar yalnızca danışmanın kendi öğrencisine ve hafta içine yazılır
        var notes = await db.MeetingNotes.Include(n => n.Student).ThenInclude(s => s.AdvisorAssignments).ToListAsync();
        Assert.All(notes, n => Assert.Contains(n.Student.AdvisorAssignments, a => a.AdvisorId == n.AdvisorId));
        Assert.All(notes, n => Assert.False(n.MeetingDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday));
    }

    [Fact]
    public async Task Low_gpa_note_goes_only_to_a_student_below_the_threshold()
    {
        await StartAsync(School);

        await using var db = fixture.CreateContext();
        var low = Assert.Single(await LowGpaNotesAsync(db));
        Assert.Equal("223301911", low.Student.StudentNumber);             // okuyan öğrenciler içinde GANO'su 2.00 altındaki tek kişi
        Assert.True(await db.Alerts.AnyAsync(a => a.StudentId == low.StudentId && a.Type == AlertType.LowGpa));   // uyarıyı sistem hesaplar
    }

    [Fact]
    public async Task Low_gpa_note_is_not_written_when_no_student_is_below_the_threshold()
    {
        var snapshot = await School();
        await StartAsync(() => Task.FromResult(snapshot with
        {
            Students = [.. snapshot.Students.Select(s => s.Gpa < 2 ? s with { Gpa = 2.50m } : s)]
        }));

        await using var db = fixture.CreateContext();
        Assert.True(await db.MeetingNotes.AnyAsync());
        Assert.Empty(await LowGpaNotesAsync(db));
    }

    [Fact]
    public async Task Second_start_does_not_duplicate_records()
    {
        await StartAsync(School);
        int notes, appointments, documents;
        await using (var db = fixture.CreateContext())
        {
            (notes, appointments, documents) = (await db.MeetingNotes.CountAsync(), await db.Appointments.CountAsync(), await db.Documents.CountAsync());
        }

        await StartAsync(() => throw new InvalidOperationException("Dolu veritabanında okula yeniden istek gitmemeli."));

        await using (var db = fixture.CreateContext())
        {
            Assert.Equal((notes, appointments, documents),
                (await db.MeetingNotes.CountAsync(), await db.Appointments.CountAsync(), await db.Documents.CountAsync()));
            Assert.Equal(1, await db.SyncRuns.CountAsync());
        }
    }

    [Fact]
    public async Task Api_starts_without_sample_records_when_the_school_service_is_down()
    {
        await StartAsync(() => throw new InvalidOperationException("OBİS servisine ulaşılamadı."));

        await using var db = fixture.CreateContext();
        Assert.False((await db.SyncRuns.SingleAsync()).Succeeded);
        Assert.False(await db.MeetingNotes.AnyAsync());
        Assert.False(await db.AdvisorAvailabilities.AnyAsync());
    }

    [Fact]
    public async Task Backup_source_also_gets_sample_records()
    {
        await StartAsync(source: null);                                    // uygulama içi sahte veri ("yedek" profili)

        await using var db = fixture.CreateContext();
        Assert.True((await db.SyncRuns.SingleAsync()).Succeeded);
        Assert.True(await db.MeetingNotes.AnyAsync());
        Assert.Equal(2, await db.AdvisorAvailabilities.Select(a => a.AdvisorId).Distinct().CountAsync());
        Assert.True(await db.Appointments.AnyAsync());
        Assert.True(await db.Documents.AnyAsync());
    }

    private static Task<List<MeetingNote>> LowGpaNotesAsync(DbContext db) =>
        db.Set<MeetingNote>().Include(n => n.Student).Where(n => n.Summary.StartsWith("GANO")).ToListAsync();

    private static Task<ObisSnapshot> School()
    {
        var options = new ObisOptions { Source = "Http", DepartmentCodes = [SchoolApiStub.Department] };
        options.Http.RequestDelayMilliseconds = 0;
        return new HttpObisDataSource(new SchoolApiStub().Client(), new FixedOptions(options), AppClock.Turkey(TimeProvider.System)).GetSnapshotAsync();
    }

    /// <summary>API'yi ilk açılış ayarlarıyla başlatır (senkronizasyon + örnek kayıtlar) ve kapatır.</summary>
    private async Task StartAsync(Func<Task<ObisSnapshot>>? source)
    {
        await using var api = fixture.Factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Obis:SyncOnStartup", "true");
            builder.UseSetting("DemoUsers:Enabled", "true");
            if (source is not null)
            {
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<IObisDataSource>();
                    services.AddScoped<IObisDataSource>(_ => new DelegateSource(source));
                });
            }
        });
        api.CreateClient().Dispose();
    }

    private sealed class DelegateSource(Func<Task<ObisSnapshot>> source) : IObisDataSource
    {
        public Task<ObisSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default) => source();
    }

    private sealed class FixedOptions(ObisOptions value) : IOptionsMonitor<ObisOptions>
    {
        public ObisOptions CurrentValue => value;
        public ObisOptions Get(string? name) => value;
        public IDisposable? OnChange(Action<ObisOptions, string?> listener) => null;
    }
}
