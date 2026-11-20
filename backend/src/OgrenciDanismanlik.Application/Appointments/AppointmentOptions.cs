namespace OgrenciDanismanlik.Application.Appointments;

/// <summary>appsettings.json içindeki "Appointments" bölümü.</summary>
public class AppointmentOptions
{
    public const string SectionName = "Appointments";

    /// <summary>Randevu dilimi süresi (dakika). Tüm danışmanlar için aynıdır; saatler bu ızgaraya uyar.</summary>
    public int SlotMinutes { get; set; } = 20;

    /// <summary>En fazla kaç gün sonrası için randevu alınabilir.</summary>
    public int BookingHorizonDays { get; set; } = 28;
}
