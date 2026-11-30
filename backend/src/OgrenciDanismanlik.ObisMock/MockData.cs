using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Infrastructure.Obis.Fake;

namespace OgrenciDanismanlik.ObisMock;

/// <summary>
/// Servisin sunduğu sahte veri. Aynı gün için her zaman aynı veri üretilir; üretim maliyetli olduğu için
/// gün değişene kadar bellekte tutulur.
/// </summary>
public sealed class MockData(IAppClock clock)
{
    private readonly Lock gate = new();
    private (DateOnly Day, ObisSnapshot Snapshot)? cache;

    public ObisSnapshot Snapshot
    {
        get
        {
            var today = clock.Today;
            lock (gate)
            {
                if (cache is not { } c || c.Day != today)
                {
                    cache = (today, FakeObisDataSource.Generate(today));
                }
                return cache.Value.Snapshot;
            }
        }
    }
}
