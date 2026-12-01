namespace OgrenciDanismanlik.Domain.Enums;

/// <summary>
/// Otomatik uyarı türü (rapor F7). Eşik bölüm ayarlarından gelir; veritabanında metin olarak tutulur.
/// Ders verisi OBİS'ten alınamadığı için devamsızlık, ders tekrarı ve eksik ders uyarıları 5.9'da kaldırıldı.
/// </summary>
public enum AlertType
{
    /// <summary>GANO eşiğin altında.</summary>
    LowGpa
}
