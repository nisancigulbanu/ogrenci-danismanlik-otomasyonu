namespace OgrenciDanismanlik.Application.Auth;

/// <summary>appsettings.json içindeki "Jwt" bölümü. SigningKey gizlidir; user-secrets / ortam değişkeninde tutulur.</summary>
public class AuthOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "OgrenciDanismanlik";
    public string Audience { get; set; } = "OgrenciDanismanlik";
    public string SigningKey { get; set; } = "";
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 7;
}
