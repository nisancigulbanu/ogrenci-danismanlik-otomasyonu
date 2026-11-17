namespace OgrenciDanismanlik.Application.Obis;

/// <summary>
/// OBİS verisinin okunduğu tek nokta. Şu an sahte veri üreten implementasyon kullanılır;
/// Bilgi İşlem erişimi gelince yalnızca yeni bir implementasyon yazılır.
/// Bu arayüz yalnızca okur; OBİS'e hiçbir zaman yazılmaz.
/// </summary>
public interface IObisDataSource
{
    Task<ObisSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default);
}
