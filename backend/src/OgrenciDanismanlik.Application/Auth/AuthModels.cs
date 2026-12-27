namespace OgrenciDanismanlik.Application.Auth;

/// <summary>
/// Kurumsal e-posta ve şifreyle giriş. Şifre OBİS'e doğrulatılır, uygulamada hiçbir yere yazılmaz.
/// RememberMe: web'de refresh cookie'si kalıcı olur (tarayıcı kapanınca silinmez).
/// </summary>
public sealed record LoginRequest(string Email, string Password, bool RememberMe = false);

/// <summary>Tarayıcı dışı istemci içindir (ör. kabul betiği); web istemcisi refresh token'ı cookie ile gönderir.</summary>
public sealed record RefreshRequest(string? RefreshToken);

/// <summary>Birden çok rolü olan kullanıcının (bölüm başkanı) görünüm değiştirmesi. RefreshToken yalnızca tarayıcı dışı istemciden gövdede gelir.</summary>
public sealed record SwitchRoleRequest(string Role, string? RefreshToken = null);

/// <summary>
/// Oturumdaki kullanıcı. Roles yalnızca AKTİF rolü içerir (yetki kuralları tek role göre çalışır);
/// AvailableRoles kullanıcının geçebileceği tüm rollerdir (ör. bölüm başkanı: Advisor + DepartmentAdmin).
/// UserName, kullanıcının kurumsal e-postasıdır.
/// </summary>
public sealed record UserInfo(
    string Id,
    string UserName,
    string DisplayName,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> AvailableRoles,
    int? StudentId,
    int? AdvisorId,
    int? DepartmentId,
    bool KvkkConsentRequired);

/// <summary>Giriş/yenileme sonrası istemciye dönen token'lar ve kullanıcı bilgisi. Web istemcisinde RefreshToken boştur (cookie'dedir).</summary>
public sealed record AuthResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    string? RefreshToken,
    DateTime RefreshTokenExpiresAt,
    UserInfo User);

public sealed record KvkkNotice(string Version, string Content);

public enum AuthError
{
    InvalidCredentials,
    LockedOut,
    InactiveAccount,
    InvalidRefreshToken,
    UserNotFound,
    Forbidden,
    ValidationFailed,

    /// <summary>OBİS kimlik doğrulama servisine ulaşılamadı (503); şifrenin yanlış olduğu anlamına gelmez.</summary>
    ServiceUnavailable
}

/// <summary>Başarılı sonuç veya hata kodu + kullanıcıya gösterilecek Türkçe mesajlar.</summary>
public sealed record AuthResult<T>(T? Value, AuthError? Error, IReadOnlyList<string> Messages)
{
    public bool Succeeded => Error is null;

    public static AuthResult<T> Ok(T value) => new(value, null, []);

    public static AuthResult<T> Fail(AuthError error, params string[] messages) => new(default, error, messages);
}
