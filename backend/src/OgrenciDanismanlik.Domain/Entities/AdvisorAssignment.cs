using OgrenciDanismanlik.Domain.Common;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>
/// Danışman-öğrenci eşleşmesi. Geçmiş korunur: danışman değişince eski kayıt silinmez,
/// EndDate doldurularak kapatılır. Bir öğrencinin aynı anda tek aktif (EndDate boş) ataması olur.
/// </summary>
public class AdvisorAssignment : IAuditedEntity
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public int AdvisorId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public AssignmentSource Source { get; set; }

    /// <summary>Yöneticinin atama notu. Serbest metin kişisel bilgi içerebilir; audit log'a içeriği yazılmaz.</summary>
    [AuditMasked]
    public string? Note { get; set; }

    public bool IsActive => EndDate is null;

    public Student Student { get; set; } = null!;
    public Advisor Advisor { get; set; } = null!;
}
