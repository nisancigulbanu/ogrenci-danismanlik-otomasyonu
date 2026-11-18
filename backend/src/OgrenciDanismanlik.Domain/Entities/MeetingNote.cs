using OgrenciDanismanlik.Domain.Common;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>
/// Danışmanlık görüşmesi kaydı (rapor F6, Senaryo 2). Projenin kendi verisidir.
/// Notu yalnızca öğrencinin aktif danışmanı yazar; yazarlık (AdvisorId) danışman değişse de korunur,
/// böylece yeni danışman geçmişi görür ama eski danışmanın notunu değiştiremez.
/// </summary>
public class MeetingNote : IAuditedEntity
{
    public int Id { get; set; }
    public int StudentId { get; set; }

    /// <summary>Notu yazan danışman.</summary>
    public int AdvisorId { get; set; }

    /// <summary>Görüşmenin yapıldığı gün.</summary>
    public DateOnly MeetingDate { get; set; }
    public MeetingType MeetingType { get; set; }
    public MeetingTopic Topic { get; set; }

    // Serbest metinler kişisel bilgi içerebilir; audit log'a içerikleri yazılmaz
    [AuditMasked]
    public required string Summary { get; set; }

    [AuditMasked]
    public string? Decision { get; set; }

    [AuditMasked]
    public string? NextStep { get; set; }

    /// <summary>Öğrenci yalnızca bu alan açık olan notları görür.</summary>
    public bool IsSharedWithStudent { get; set; }

    /// <summary>Danışmanın takip işareti (öğrenciye gösterilmez).</summary>
    public bool RequiresFollowUp { get; set; }

    /// <summary>Planlanan sonraki görüşme; yalnızca takip işareti varken dolu olur.</summary>
    public DateOnly? NextMeetingDate { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public Student Student { get; set; } = null!;
    public Advisor Advisor { get; set; } = null!;
}
