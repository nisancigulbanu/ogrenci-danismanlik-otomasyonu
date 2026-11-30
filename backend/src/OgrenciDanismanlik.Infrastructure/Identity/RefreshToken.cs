namespace OgrenciDanismanlik.Infrastructure.Identity;

/// <summary>
/// Refresh token kaydı. Token'ın kendisi değil SHA-256 özeti saklanır; veritabanı sızsa bile token'lar kullanılamaz.
/// </summary>
public class RefreshToken
{
    public long Id { get; set; }
    public required string UserId { get; set; }
    public required string TokenHash { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }

    /// <summary>Bu oturumun aktif rolü (bölüm başkanı danışman ve bölüm başkanı görünümleri arasında geçer). Boşsa varsayılan rol.</summary>
    public string? ActiveRole { get; set; }

    public AppUser User { get; set; } = null!;
}
