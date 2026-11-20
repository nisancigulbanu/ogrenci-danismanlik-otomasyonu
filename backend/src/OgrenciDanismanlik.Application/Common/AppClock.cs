using Microsoft.Extensions.Options;

namespace OgrenciDanismanlik.Application.Common;

/// <summary>
/// Uygulamanın tek saat noktası. "Bugün" ve "şimdi" sunucunun saat diliminden değil, ayardaki saat diliminden
/// (Academic:TimeZoneId, varsayılan Europe/Istanbul) hesaplanır. Böylece uygulama UTC'de çalışan bir sunucuya
/// kurulsa da randevu saatleri, takip tarihleri ve dönem hesabı Türkiye saatine göre doğru kalır.
/// </summary>
public interface IAppClock
{
    /// <summary>Şimdiki zaman, UTC (CreatedAt gibi damgalar için).</summary>
    DateTime UtcNow { get; }

    /// <summary>Şimdiki zaman, uygulamanın saat diliminde duvar saati (Kind = Unspecified).</summary>
    DateTime LocalNow { get; }

    /// <summary>Uygulamanın saat dilimine göre bugün.</summary>
    DateOnly Today { get; }

    TimeZoneInfo TimeZone { get; }
}

public sealed class AppClock : IAppClock
{
    private readonly TimeProvider time;

    public AppClock(TimeProvider time, IOptions<AcademicOptions> options)
        : this(time, options.Value.TimeZoneId)
    {
    }

    public AppClock(TimeProvider time, string timeZoneId)
    {
        this.time = time;
        try
        {
            TimeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException or ArgumentException)
        {
            throw new InvalidOperationException(
                $"Academic:TimeZoneId ayarındaki saat dilimi bulunamadı: '{timeZoneId}'. Örnek: Europe/Istanbul.", ex);
        }
    }

    /// <summary>Testler ve DI dışı kullanım için: Türkiye saatiyle çalışan saat.</summary>
    public static AppClock Turkey(TimeProvider time) => new(time, AcademicOptions.DefaultTimeZoneId);

    public TimeZoneInfo TimeZone { get; }

    public DateTime UtcNow => time.GetUtcNow().UtcDateTime;

    public DateTime LocalNow => TimeZoneInfo.ConvertTime(time.GetUtcNow(), TimeZone).DateTime;

    public DateOnly Today => DateOnly.FromDateTime(LocalNow);
}
