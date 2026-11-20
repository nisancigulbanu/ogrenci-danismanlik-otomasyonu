namespace OgrenciDanismanlik.Domain.Enums;

/// <summary>
/// Randevunun saklanan durumu. "Süresi doldu" ve "Sonuç bekliyor" saklanmaz; saate göre hesaplanır (AppointmentRules.EffectiveStatus).
/// </summary>
public enum AppointmentStatus
{
    /// <summary>Öğrenci talep etti, danışman yanıtlamadı.</summary>
    Pending,

    /// <summary>Danışman başka bir saat önerdi; öğrencinin kabulünü bekliyor.</summary>
    Proposed,

    Approved,
    Rejected,
    Cancelled,
    Completed,

    /// <summary>Öğrenci randevuya gelmedi.</summary>
    NoShow
}
