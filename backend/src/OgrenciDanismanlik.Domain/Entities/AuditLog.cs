namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>Kim, hangi veriye, ne zaman erişti / neyi değiştirdi (KVKK izlenebilirliği).</summary>
public class AuditLog
{
    public long Id { get; set; }
    public DateTime OccurredAt { get; set; }

    /// <summary>Giriş yapmamış istekler (ör. başarısız giriş denemesi) için boş olabilir.</summary>
    public string? UserId { get; set; }

    /// <summary>Örn. "Login", "StudentViewed", "MeetingNoteUpdated".</summary>
    public required string Action { get; set; }
    public string? EntityType { get; set; }
    public string? EntityId { get; set; }
    public string? IpAddress { get; set; }
    public string? Details { get; set; }
}
