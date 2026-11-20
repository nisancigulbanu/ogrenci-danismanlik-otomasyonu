using OgrenciDanismanlik.Application.Common;

namespace OgrenciDanismanlik.UnitTests;

public class AppClockTests
{
    /// <summary>Sunucunun saat dilimi UTC olan sahte saat (ör. bulutta çalışan bir sunucu).</summary>
    private sealed class UtcServerTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    [Fact]
    public void Utc_server_still_returns_turkey_time()
    {
        // UTC 22:30 = Türkiye 01:30 (UTC+3), ertesi gün
        var provider = new UtcServerTimeProvider(new DateTimeOffset(2026, 11, 20, 22, 30, 0, TimeSpan.Zero));
        var clock = AppClock.Turkey(provider);

        // Sunucunun kendi "yerel" saati hâlâ 20 Kasım'dır; uygulama bunu kullanmamalı
        Assert.Equal(new DateOnly(2026, 11, 20), DateOnly.FromDateTime(provider.GetLocalNow().DateTime));

        Assert.Equal(new DateOnly(2026, 11, 21), clock.Today);
        Assert.Equal(new DateTime(2026, 11, 21, 1, 30, 0), clock.LocalNow);
        Assert.Equal(DateTimeKind.Unspecified, clock.LocalNow.Kind);
        Assert.Equal(new DateTime(2026, 11, 20, 22, 30, 0, DateTimeKind.Utc), clock.UtcNow);
    }

    [Fact]
    public void Time_zone_comes_from_settings()
    {
        var provider = new UtcServerTimeProvider(new DateTimeOffset(2026, 11, 20, 22, 30, 0, TimeSpan.Zero));
        var clock = new AppClock(provider, "UTC");

        Assert.Equal(new DateOnly(2026, 11, 20), clock.Today);
    }

    [Fact]
    public void Invalid_time_zone_fails_fast()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => new AppClock(TimeProvider.System, "Mars/Olympus"));
        Assert.Contains("TimeZoneId", ex.Message);
    }
}
