namespace OgrenciDanismanlik.Application.Auth;

public interface IAuthService
{
    /// <summary>
    /// Kurumsal e-posta + şifreyle giriş: e-posta yerel (OBİS'ten senkronize) veride bir kişiyle eşleşmeli, şifre OBİS'te doğrulanır.
    /// Hesap ilk girişte otomatik açılır; roller her seferinde yerel veriden hesaplanır.
    /// </summary>
    Task<AuthResult<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);

    /// <summary>Refresh token'ı yeniler (eski token iptal edilir). İptal edilmiş bir token tekrar kullanılırsa kullanıcının tüm oturumları kapatılır.</summary>
    Task<AuthResult<AuthResponse>> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default);

    Task LogoutAsync(string userId, string refreshToken, CancellationToken cancellationToken = default);

    Task<AuthResult<UserInfo>> GetUserAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// KVKK metinlerinin güncel sürümünü onaylar (9.3): rolün tüm maddeleri işaretli olmalıdır (rıza vermeden sisteme
    /// girilmez). Her madde ConsentRecords'a yazılır; yeni token çifti döner.
    /// </summary>
    Task<AuthResult<AuthResponse>> AcceptKvkkNoticeAsync(string userId, KvkkConsentRequest request, CancellationToken cancellationToken = default);

    /// <summary>Oturumun aktif rolünü değiştirir (yalnızca kullanıcının sahip olduğu rollere); mevcut refresh token iptal edilir, yeni çift döner.</summary>
    Task<AuthResult<AuthResponse>> SwitchRoleAsync(string userId, string refreshToken, string role, CancellationToken cancellationToken = default);
}

/// <summary>
/// Kimlik doğrulama OBİS'te yapılır: e-posta ve şifre gönderilir, yalnızca doğru/yanlış döner.
/// Uygulama şifre saklamaz. İleride kurumsal giriş (SSO) gelirse aynı yere yeni bir implementasyon yazılır.
/// Servise ulaşılamazsa <see cref="ObisAuthenticationUnavailableException"/> fırlatılır (yanlış şifreden ayrılsın diye).
/// </summary>
public interface IObisAuthenticator
{
    Task<bool> VerifyAsync(string email, string password, CancellationToken cancellationToken = default);
}

public sealed class ObisAuthenticationUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Access token (JWT) üretimi. Api katmanında implemente edilir.</summary>
public interface ITokenService
{
    (string Token, DateTime ExpiresAt) CreateAccessToken(UserInfo user);
}

/// <summary>KVKK aydınlatma metnini ve sürümünü sağlar.</summary>
public interface IKvkkNoticeProvider
{
    KvkkNotice GetNotice();

    /// <summary>Tüm KVKK metinleri ve role göre onay maddeleri (9.3).</summary>
    KvkkDocuments GetDocuments();
}
