using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>
/// KVKK onay geçmişi (9.3): her onay ve geri alma, madde başına bir satır olarak tarihiyle yazılır; satırlar değiştirilmez
/// ve silinmez (rızanın ispatı). Granted = false: rıza geri alındı. Metinlerin kendisi değil, onaylanan sürümü tutulur.
/// </summary>
public class ConsentRecord
{
    public long Id { get; set; }

    /// <summary>Hesap (Identity kullanıcısı).</summary>
    public required string UserId { get; set; }

    /// <summary>Öğrenci hesabıysa öğrenci; danışman ekranındaki rıza durumu bundan hesaplanır.</summary>
    public int? StudentId { get; set; }

    public Student? Student { get; set; }

    public ConsentKind Kind { get; set; }

    /// <summary>Onaylanan metin sürümü (Kvkk:NoticeVersion).</summary>
    public required string Version { get; set; }

    public bool Granted { get; set; }

    public DateTime OccurredAt { get; set; }
}
