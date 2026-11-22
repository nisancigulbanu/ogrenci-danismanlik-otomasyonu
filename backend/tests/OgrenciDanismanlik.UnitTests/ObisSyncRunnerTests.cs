using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Obis;

namespace OgrenciDanismanlik.UnitTests;

/// <summary>Gece görevi ve "Şimdi çalıştır" aynı kilidi paylaşır: aynı anda tek senkronizasyon.</summary>
public class ObisSyncRunnerTests
{
    [Fact]
    public async Task Only_one_run_at_a_time_and_lock_is_released_afterwards()
    {
        var sync = new BlockingSyncService();
        var runner = CreateRunner(sync);

        Assert.True(runner.TryStart(SyncTrigger.Manual, "u1"));
        await sync.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(runner.IsRunning);
        Assert.False(runner.TryStart(SyncTrigger.Manual, "u2"));

        // Gece görevi de kilidi bekler; elle çalıştırma bitmeden başlamaz
        var nightly = runner.RunAsync(SyncTrigger.Scheduled, CancellationToken.None);
        await Task.Delay(100);
        Assert.Single(sync.Calls);

        sync.Release();
        await nightly.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.False(runner.IsRunning);
        Assert.Equal([(SyncTrigger.Manual, "u1"), (SyncTrigger.Scheduled, null)], sync.Calls);
        Assert.True(runner.TryStart(SyncTrigger.Manual, "u3"));
    }

    [Fact]
    public async Task Unexpected_error_still_releases_the_lock()
    {
        var sync = new BlockingSyncService { Throw = true };
        var runner = CreateRunner(sync);
        sync.Release();

        await runner.RunAsync(SyncTrigger.Scheduled, CancellationToken.None);

        Assert.False(runner.IsRunning);
        Assert.True(runner.TryStart(SyncTrigger.Manual, null));
    }

    private static ObisSyncRunner CreateRunner(IObisSyncService sync)
    {
        var services = new ServiceCollection().AddScoped(_ => sync).BuildServiceProvider();
        return new ObisSyncRunner(services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new ObisOptions()), NullLogger<ObisSyncRunner>.Instance);
    }

    private sealed class BlockingSyncService : IObisSyncService
    {
        private readonly TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public List<(SyncTrigger, string?)> Calls { get; } = [];
        public bool Throw { get; init; }

        public void Release() => release.TrySetResult();

        public async Task<ObisSyncResult> RunAsync(
            SyncTrigger trigger = SyncTrigger.Scheduled, string? triggeredByUserId = null, bool notify = true,
            CancellationToken cancellationToken = default)
        {
            lock (Calls)
            {
                Calls.Add((trigger, triggeredByUserId));
            }
            Started.TrySetResult();
            await release.Task;
            return Throw ? throw new InvalidOperationException("veritabanına ulaşılamadı") : new ObisSyncResult(true, 0, 0, 0, null);
        }
    }
}
