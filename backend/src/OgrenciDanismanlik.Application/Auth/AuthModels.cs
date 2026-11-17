namespace OgrenciDanismanlik.Application.Auth;

public sealed record LoginRequest(string UserName, string Password);

public sealed record RefreshRequest(string RefreshToken);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record UserInfo(
    string Id,
    string UserName,
    string DisplayName,
    IReadOnlyList<string> Roles,
    int? StudentId,
    int? AdvisorId,
    int? DepartmentId,
    bool MustChangePassword,
    bool KvkkConsentRequired);

/// <summary>Giriş/yenileme sonrası istemciye dönen token'lar ve kullanıcı bilgisi.</summary>
public sealed record AuthResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt,
    UserInfo User);

public sealed record PasswordResetResponse(string UserName, string TemporaryPassword);

public sealed record KvkkNotice(string Version, string Content);

public enum AuthError
{
    InvalidCredentials,
    LockedOut,
    InactiveAccount,
    InvalidRefreshToken,
    UserNotFound,
    Forbidden,
    ValidationFailed
}

/// <summary>Başarılı sonuç veya hata kodu + kullanıcıya gösterilecek Türkçe mesajlar.</summary>
public sealed record AuthResult<T>(T? Value, AuthError? Error, IReadOnlyList<string> Messages)
{
    public bool Succeeded => Error is null;

    public static AuthResult<T> Ok(T value) => new(value, null, []);

    public static AuthResult<T> Fail(AuthError error, params string[] messages) => new(default, error, messages);
}
