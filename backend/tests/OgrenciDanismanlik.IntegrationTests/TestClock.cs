using OgrenciDanismanlik.Application.Common;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>
/// Testlerde "bugün", uygulamayla aynı noktadan (IAppClock, Europe/Istanbul) hesaplanır;
/// test makinesinin saat dilimi sonucu etkilemez.
/// </summary>
public static class TestClock
{
    private static readonly AppClock Clock = AppClock.Turkey(TimeProvider.System);

    public static DateOnly Today => Clock.Today;

    public static DateTime LocalNow => Clock.LocalNow;
}
