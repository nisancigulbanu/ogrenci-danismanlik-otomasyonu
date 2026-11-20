using OgrenciDanismanlik.Domain.Common;

namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>
/// Bölümün uyarı eşikleri (rapor Bölüm 4: eşikleri bölüm yetkilisi ayarlar). Kayıt yoksa varsayılanlar kullanılır.
/// Değişiklikler audit log'a yazılır.
/// </summary>
public class DepartmentAlertSettings : IAuditedEntity
{
    public int DepartmentId { get; set; }

    /// <summary>GANO bu değerin altındaysa uyarı (eşit olması uyarı değildir).</summary>
    public decimal GpaThreshold { get; set; }

    /// <summary>Devamsızlık sınırına bu kadar hafta (veya daha az) kalınca uyarı.</summary>
    public int AbsenceMarginWeeks { get; set; }

    /// <summary>Ders bu kadar kez (veya daha fazla) alınıyorsa uyarı; 3 = "ikinci tekrar".</summary>
    public int RepeatAttemptThreshold { get; set; }

    /// <summary>Geride kalmış, bu dönem açık ama alınmamış zorunlu ders sayısı bu değere ulaşınca uyarı.</summary>
    public int MissingCourseThreshold { get; set; }

    public DateTime UpdatedAt { get; set; }

    public Department Department { get; set; } = null!;
}
