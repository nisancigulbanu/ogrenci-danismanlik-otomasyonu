namespace OgrenciDanismanlik.Domain.Enums;

/// <summary>Burs satırının türü (5.5). KYK'nın iki seçeneği hazır gelir ve aynı anda seçilemez.</summary>
public enum ScholarshipType
{
    /// <summary>KYK Bursu (karşılıksız).</summary>
    KykScholarship,

    /// <summary>KYK Öğrenim Kredisi (geri ödemeli).</summary>
    KykLoan,

    /// <summary>Başka kurum, vakıf veya belediye; kurum adını ve geri ödemeli olup olmadığını öğrenci yazar.</summary>
    Other
}
