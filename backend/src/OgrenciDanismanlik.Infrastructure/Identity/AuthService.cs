using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Auth;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.Infrastructure.Identity;

public class AuthService(
    UserManager<AppUser> userManager,
    SignInManager<AppUser> signInManager,
    AppDbContext db,
    ITokenService tokenService,
    IKvkkNoticeProvider kvkkNoticeProvider,
    IAuditLogger audit,
    TimeProvider time,
    IOptions<AuthOptions> options) : IAuthService
{
    public const int LockoutMinutes = 15;
    public const int MaxFailedAttempts = 5;

    private const string InvalidCredentialsMessage = "Kullanıcı adı veya şifre hatalı.";
    private const string SessionExpiredMessage = "Oturumunuzun süresi doldu. Lütfen tekrar giriş yapın.";

    public async Task<AuthResult<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var userName = request.UserName.Trim();
        var user = await userManager.FindByNameAsync(userName);
        if (user is null)
        {
            await audit.LogAsync(AuditActions.LoginFailed, details: $"Bilinmeyen kullanıcı adı: {Truncate(userName, 100)}", cancellationToken: cancellationToken);
            return AuthResult<AuthResponse>.Fail(AuthError.InvalidCredentials, InvalidCredentialsMessage);
        }

        // lockoutOnFailure: hatalı denemeleri sayar, sınır aşılınca hesabı kilitler
        var result = await signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            await audit.LogAsync(AuditActions.AccountLockedOut, user.Id, cancellationToken: cancellationToken);
            return AuthResult<AuthResponse>.Fail(AuthError.LockedOut,
                $"Çok sayıda hatalı deneme nedeniyle hesabınız geçici olarak kilitlendi. {LockoutMinutes} dakika sonra tekrar deneyin.");
        }
        if (!result.Succeeded)
        {
            await audit.LogAsync(AuditActions.LoginFailed, user.Id, details: "Hatalı şifre", cancellationToken: cancellationToken);
            return AuthResult<AuthResponse>.Fail(AuthError.InvalidCredentials, InvalidCredentialsMessage);
        }
        if (!await IsLinkedRecordActiveAsync(user, cancellationToken))
        {
            await audit.LogAsync(AuditActions.LoginFailed, user.Id, details: "Pasif hesap", cancellationToken: cancellationToken);
            return AuthResult<AuthResponse>.Fail(AuthError.InactiveAccount,
                "Hesabınız aktif değil. Bölüm sekreterliğiyle iletişime geçin.");
        }

        await audit.LogAsync(AuditActions.LoginSucceeded, user.Id, cancellationToken: cancellationToken);
        return AuthResult<AuthResponse>.Ok(await IssueTokensAsync(user, cancellationToken));
    }

    public async Task<AuthResult<AuthResponse>> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        var now = Now();
        var hash = Hash(refreshToken);
        var stored = await db.RefreshTokens.Include(t => t.User)
            .SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);

        if (stored is null || stored.ExpiresAt <= now)
        {
            return AuthResult<AuthResponse>.Fail(AuthError.InvalidRefreshToken, SessionExpiredMessage);
        }
        if (stored.RevokedAt is not null)
        {
            // Daha önce kullanılmış (iptal edilmiş) bir token tekrar geldi: çalınmış olabilir, tüm oturumları kapat
            await RevokeAllAsync(stored.UserId, cancellationToken);
            await audit.LogAsync(AuditActions.RefreshTokenReuseDetected, stored.UserId, cancellationToken: cancellationToken);
            return AuthResult<AuthResponse>.Fail(AuthError.InvalidRefreshToken, SessionExpiredMessage);
        }
        if (await userManager.IsLockedOutAsync(stored.User) || !await IsLinkedRecordActiveAsync(stored.User, cancellationToken))
        {
            await RevokeAllAsync(stored.UserId, cancellationToken);
            return AuthResult<AuthResponse>.Fail(AuthError.InvalidRefreshToken, SessionExpiredMessage);
        }

        stored.RevokedAt = now;
        return AuthResult<AuthResponse>.Ok(await IssueTokensAsync(stored.User, cancellationToken));
    }

    public async Task LogoutAsync(string userId, string refreshToken, CancellationToken cancellationToken = default)
    {
        var hash = Hash(refreshToken);
        await db.RefreshTokens
            .Where(t => t.UserId == userId && t.TokenHash == hash && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, Now()), cancellationToken);
        await audit.LogAsync(AuditActions.Logout, userId, cancellationToken: cancellationToken);
    }

    public async Task<AuthResult<UserInfo>> GetUserAsync(string userId, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId);
        return user is null
            ? AuthResult<UserInfo>.Fail(AuthError.UserNotFound, "Kullanıcı bulunamadı.")
            : AuthResult<UserInfo>.Ok(await BuildUserInfoAsync(user));
    }

    public async Task<AuthResult<AuthResponse>> ChangePasswordAsync(
        string userId, ChangePasswordRequest request, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return AuthResult<AuthResponse>.Fail(AuthError.UserNotFound, "Kullanıcı bulunamadı.");
        }

        var result = await userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            return AuthResult<AuthResponse>.Fail(AuthError.ValidationFailed, result.Errors.Select(e => e.Description).ToArray());
        }

        user.MustChangePassword = false;
        await userManager.UpdateAsync(user);

        // Şifre değişince diğer cihazlardaki oturumlar kapatılır
        await RevokeAllAsync(user.Id, cancellationToken);
        await audit.LogAsync(AuditActions.PasswordChanged, user.Id, cancellationToken: cancellationToken);
        return AuthResult<AuthResponse>.Ok(await IssueTokensAsync(user, cancellationToken));
    }

    public async Task<AuthResult<AuthResponse>> AcceptKvkkNoticeAsync(string userId, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return AuthResult<AuthResponse>.Fail(AuthError.UserNotFound, "Kullanıcı bulunamadı.");
        }

        // Sıra: önce şifre değişikliği, sonra KVKK onayı (hesap kapısı da aynı sırayı uygular)
        if (user.MustChangePassword)
        {
            return AuthResult<AuthResponse>.Fail(AuthError.Forbidden, "Önce şifrenizi değiştirmeniz gerekiyor.");
        }

        var version = kvkkNoticeProvider.GetNotice().Version;
        user.KvkkConsentVersion = version;
        user.KvkkConsentAt = Now();
        await userManager.UpdateAsync(user);

        await audit.LogAsync(AuditActions.KvkkConsentGiven, user.Id, details: $"Sürüm {version}", cancellationToken: cancellationToken);
        return AuthResult<AuthResponse>.Ok(await IssueTokensAsync(user, cancellationToken));
    }

    public async Task<AuthResult<PasswordResetResponse>> ResetPasswordAsync(
        string actorUserId, string targetUserName, CancellationToken cancellationToken = default)
    {
        var actor = await userManager.FindByIdAsync(actorUserId);
        var target = await userManager.FindByNameAsync(targetUserName.Trim());
        if (actor is null || target is null)
        {
            return AuthResult<PasswordResetResponse>.Fail(AuthError.UserNotFound, "Kullanıcı bulunamadı.");
        }

        // Bölüm yetkilisi yalnızca öğrenci ve danışman şifrelerini sıfırlayabilir; sistem yöneticisi herkesi
        var actorRoles = await userManager.GetRolesAsync(actor);
        var targetRoles = await userManager.GetRolesAsync(target);
        var allowed = actorRoles.Contains(Roles.SystemAdmin) ||
                      (actorRoles.Contains(Roles.DepartmentAdmin) && targetRoles.All(r => r is Roles.Student or Roles.Advisor));
        if (!allowed)
        {
            return AuthResult<PasswordResetResponse>.Fail(AuthError.Forbidden, "Bu kullanıcının şifresini sıfırlama yetkiniz yok.");
        }

        var temporaryPassword = TemporaryPasswordGenerator.Generate();
        await userManager.RemovePasswordAsync(target);
        var result = await userManager.AddPasswordAsync(target, temporaryPassword);
        if (!result.Succeeded)
        {
            return AuthResult<PasswordResetResponse>.Fail(AuthError.ValidationFailed, result.Errors.Select(e => e.Description).ToArray());
        }

        target.MustChangePassword = true;
        await userManager.UpdateAsync(target);
        await userManager.SetLockoutEndDateAsync(target, null);
        await userManager.ResetAccessFailedCountAsync(target);
        await RevokeAllAsync(target.Id, cancellationToken);

        await audit.LogAsync(AuditActions.PasswordReset, actor.Id, entityType: "User", entityId: target.Id, cancellationToken: cancellationToken);
        return AuthResult<PasswordResetResponse>.Ok(new PasswordResetResponse(target.UserName!, temporaryPassword));
    }

    private async Task<AuthResponse> IssueTokensAsync(AppUser user, CancellationToken cancellationToken)
    {
        var info = await BuildUserInfoAsync(user);
        var (accessToken, accessExpiresAt) = tokenService.CreateAccessToken(info);

        var now = Now();
        var refreshToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        var refreshExpiresAt = now.AddDays(options.Value.RefreshTokenDays);
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id, TokenHash = Hash(refreshToken), CreatedAt = now, ExpiresAt = refreshExpiresAt
        });
        await db.SaveChangesAsync(cancellationToken);

        return new AuthResponse(accessToken, accessExpiresAt, refreshToken, refreshExpiresAt, info);
    }

    private async Task<UserInfo> BuildUserInfoAsync(AppUser user)
    {
        var roles = await userManager.GetRolesAsync(user);
        var kvkkRequired = user.KvkkConsentVersion != kvkkNoticeProvider.GetNotice().Version;
        return new UserInfo(user.Id, user.UserName!, user.DisplayName, roles.ToList(),
            user.StudentId, user.AdvisorId, user.DepartmentId, user.MustChangePassword, kvkkRequired);
    }

    /// <summary>OBİS'te pasife alınmış öğrenci/danışmanın hesabı giriş yapamaz.</summary>
    private async Task<bool> IsLinkedRecordActiveAsync(AppUser user, CancellationToken cancellationToken)
    {
        if (user.StudentId is { } studentId)
        {
            return await db.Students.AnyAsync(s => s.Id == studentId && s.IsActive, cancellationToken);
        }
        if (user.AdvisorId is { } advisorId)
        {
            return await db.Advisors.AnyAsync(a => a.Id == advisorId && a.IsActive, cancellationToken);
        }
        return true;
    }

    private Task RevokeAllAsync(string userId, CancellationToken cancellationToken) =>
        db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, Now()), cancellationToken);

    private DateTime Now() => time.GetUtcNow().UtcDateTime;

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static string Truncate(string value, int length) => value.Length <= length ? value : value[..length];
}
