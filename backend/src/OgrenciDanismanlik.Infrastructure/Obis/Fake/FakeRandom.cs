namespace OgrenciDanismanlik.Infrastructure.Obis.Fake;

/// <summary>Sabit tohumlu rastgele sayı üreteci; aynı tohumla her seferinde aynı sırayı üretir.</summary>
internal sealed class FakeRandom(int seed)
{
    private readonly Random _random = new(seed);

    /// <summary>[0, 1) aralığında sayı.</summary>
    public double Double() => _random.NextDouble();

    /// <summary>[min, max) aralığında sayı.</summary>
    public double Double(double min, double max) => min + _random.NextDouble() * (max - min);

    /// <summary>[min, max] aralığında tam sayı (iki uç dahil).</summary>
    public int Number(int min, int max) => _random.Next(min, max + 1);

    public T Pick<T>(IReadOnlyList<T> items) => items[_random.Next(items.Count)];
}
