namespace OgrenciDanismanlik.Application.Auth;

public interface IAuthService
{
    Task<AuthResult<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);

    /// <summary>Refresh token'ı yeniler (eski token iptal edilir). İptal edilmiş bir token tekrar kullanılırsa kullanıcının tüm oturumları kapatılır.</summary>
    Task<AuthResult<AuthResponse>> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default);

    Task LogoutAsync(string userId, string refreshToken, CancellationToken cancellationToken = default);

    Task<AuthResult<UserInfo>> GetUserAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>Şifreyi değiştirir, diğer oturumları kapatır ve yeni token çifti döner.</summary>
    Task<AuthResult<AuthResponse>> ChangePasswordAsync(string userId, ChangePasswordRequest request, CancellationToken cancellationToken = default);

    /// <summary>KVKK aydınlatma metninin güncel sürümünü onaylar ve yeni token çifti döner.</summary>
    Task<AuthResult<AuthResponse>> AcceptKvkkNoticeAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>Yöneticinin şifre sıfırlaması: geçici şifre üretir, kullanıcı ilk girişte değiştirmek zorundadır.</summary>
    Task<AuthResult<PasswordResetResponse>> ResetPasswordAsync(string actorUserId, string targetUserName, CancellationToken cancellationToken = default);
}

/// <summary>Access token (JWT) üretimi. Api katmanında implemente edilir.</summary>
public interface ITokenService
{
    (string Token, DateTime ExpiresAt) CreateAccessToken(UserInfo user);
}

/// <summary>KVKK aydınlatma metnini ve sürümünü sağlar.</summary>
public interface IKvkkNoticeProvider
{
    KvkkNotice GetNotice();
}
