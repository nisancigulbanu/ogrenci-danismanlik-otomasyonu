using OgrenciDanismanlik.Domain.Common;

namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>
/// Danışmanın haftalık tekrarlayan müsaitlik aralığı (rapor F9), ör. Pazartesi 10:00–11:00.
/// Aralık sistemde sabit süreli dilimlere bölünür. Saatler uygulamanın saat dilimindeki (Türkiye) duvar saatidir.
/// </summary>
public class AdvisorAvailability : IAuditedEntity
{
    public int Id { get; set; }
    public int AdvisorId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }

    public Advisor Advisor { get; set; } = null!;
}
