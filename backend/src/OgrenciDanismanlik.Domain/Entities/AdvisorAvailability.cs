using OgrenciDanismanlik.Domain.Common;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>
/// Danışmanın bir dönemdeki haftalık tekrarlayan müsaitlik aralığı (rapor F9, 8.5), ör. 2026–2027 Güz, Pazartesi 10:00–11:00.
/// Her dönemin (güz / bahar) kendi programı vardır. Dönem, Terms tablosuna bağlanmaz (akademik yıl + dönem türü):
/// gelecek dönem OBİS'ten ancak başlayınca gelir, ama danışman programını önceden girebilmelidir.
/// Aralık sistemde sabit süreli dilimlere bölünür. Saatler uygulamanın saat dilimindeki (Türkiye) duvar saatidir.
/// </summary>
public class AdvisorAvailability : IAuditedEntity
{
    public int Id { get; set; }
    public int AdvisorId { get; set; }

    /// <summary>Örn. "2026-2027" (Terms.AcademicYear ile aynı biçim).</summary>
    public required string AcademicYear { get; set; }

    /// <summary>Yalnızca güz ya da bahar; yaz okulu için ayrı program yoktur.</summary>
    public TermSeason Season { get; set; }

    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }

    public Advisor Advisor { get; set; } = null!;
}
