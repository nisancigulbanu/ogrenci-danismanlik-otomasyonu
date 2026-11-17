using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>Akademik dönem. Kaynak: akademik takvim, yönetici tarafından girilir.</summary>
public class Term
{
    public int Id { get; set; }

    /// <summary>Örn. "2026-2027".</summary>
    public required string AcademicYear { get; set; }
    public TermSeason Season { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
}
