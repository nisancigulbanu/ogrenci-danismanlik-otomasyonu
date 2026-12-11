using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Auth;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Infrastructure.Obis;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.Infrastructure.Identity;

/// <summary>
/// Giriş ve oturum. Uygulama şifre SAKLAMAZ: şifre yalnızca OBİS'e doğrulatılır (<see cref="IObisAuthenticator"/>).
/// Kimin hangi rolde olduğu OBİS'ten senkronize edilmiş yerel veriden (öğrenci, danışman, bölüm başkanı) ve
/// sistem yöneticisi e-posta listesinden hesaplanır. Hesap (AppUser) ilk girişte otomatik açılır; şifre alanı boş kalır.
/// </summary>
public class AuthService(
    UserManager<AppUser> userManager,
    AppDbContext db,
    IObisAuthenticator obis,
    ITokenService tokenService,
    IKvkkNoticeProvider kvkkNoticeProvider,
    IAuditLogger audit,
    TimeProvider time,
    IOptions<AuthOptions> options,
    IOptions<LoginOptions> loginOptions,
    IOptions<ObisOptions> obisOptions,
    ILogger<AuthService> logger) : IAuthService
{
    public const int LockoutMinutes = 15;
    public const int MaxFailedAttempts = 5;

    private const string InvalidCredentialsMessage = "E-posta veya şifre hatalı.";
    private const string SessionExpiredMessage = "Oturumunuzun süresi doldu. Lütfen tekrar giriş yapın.";
    private const string InactiveMessage = "Hesabınız aktif değil. Bölüm sekreterliğiyle iletişime geçin.";
    private const string ServiceUnavailableMessage =
        "Kimlik doğrulama servisine (OBİS) şu an ulaşılamıyor. Lütfen biraz sonra tekrar deneyin.";

    public async Task<AuthResult<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var email = (request.Email ?? "").Trim();
        var kind = LoginRules.Classify(email, StaffDomain, StudentDomain);
        if (kind == LoginEmailKind.Invalid)
        {
            return AuthResult<AuthResponse>.Fail(AuthError.ValidationFailed, LoginRules.InvalidEmailMessage);
        }

        // 1) E-posta yerel veride (OBİS'ten senkronize) bir kişiye karşılık gelmeli. Gelmiyorsa OBİS'e hiç sorulmaz.
        var person = await FindPersonAsync(email, kind, cancellationToken);
        if (person is null)
        {
            await audit.LogAsync(AuditActions.LoginFailed, details: "Sistemde kaydı olmayan e-posta", cancellationToken: cancellationToken);
            return AuthResult<AuthResponse>.Fail(AuthError.InvalidCredentials, InvalidCredentialsMessage);
        }

        // 2) Hesap yoksa açılır (şifresiz). Kilitlenme sayacı hesap üzerinde tutulduğu için doğrulamadan önce gerekir.
        var user = await FindOrCreateUserAsync(person, cancellationToken);
        if (await userManager.IsLockedOutAsync(user))
        {
            await audit.LogAsync(AuditActions.LoginFailed, user.Id, details: "Kilitli hesap", cancellationToken: cancellationToken);
            return LockedOut();
        }

        // 3) Şifre OBİS'te doğrulanır; uygulamada hiçbir yere yazılmaz ve loglanmaz
        bool valid;
        try
        {
            valid = await obis.VerifyAsync(email, request.Password ?? "", cancellationToken);
        }
        catch (ObisAuthenticationUnavailableException ex)
        {
            logger.LogWarning(ex, "OBİS kimlik doğrulama servisine ulaşılamadı.");
            return AuthResult<AuthResponse>.Fail(AuthError.ServiceUnavailable, ServiceUnavailableMessage);
        }

        if (!valid)
        {
            await userManager.AccessFailedAsync(user);
            if (await userManager.IsLockedOutAsync(user))
            {
                await audit.LogAsync(AuditActions.AccountLockedOut, user.Id, cancellationToken: cancellationToken);
                return LockedOut();
            }
            await audit.LogAsync(AuditActions.LoginFailed, user.Id, details: "Hatalı şifre", cancellationToken: cancellationToken);
            return AuthResult<AuthResponse>.Fail(AuthError.InvalidCredentials, InvalidCredentialsMessage);
        }
        await userManager.ResetAccessFailedCountAsync(user);

        var access = await ResolveAccessAsync(user, cancellationToken);
        if (access is null)
        {
            await audit.LogAsync(AuditActions.LoginFailed, user.Id, details: "Pasif hesap", cancellationToken: cancellationToken);
            return AuthResult<AuthResponse>.Fail(AuthError.InactiveAccount, InactiveMessage);
        }

        await audit.LogAsync(AuditActions.LoginSucceeded, user.Id, cancellationToken: cancellationToken);
        return AuthResult<AuthResponse>.Ok(await IssueTokensAsync(user, access, requestedRole: null, cancellationToken));
    }

    public async Task<AuthResult<AuthResponse>> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        var stored = await FindUsableRefreshTokenAsync(refreshToken, cancellationToken);
        if (stored.Error is { } error)
        {
            return AuthResult<AuthResponse>.Fail(error, SessionExpiredMessage);
        }

        var token = stored.Token!;
        // Roller her yenilemede yeniden hesaplanır: OBİS'te başkan değiştiyse veya öğrenci ayrıldıysa en geç bir sonraki yenilemede yansır
        var access = await userManager.IsLockedOutAsync(token.User) ? null : await ResolveAccessAsync(token.User, cancellationToken);
        if (access is null)
        {
            await RevokeAllAsync(token.UserId, cancellationToken);
            return AuthResult<AuthResponse>.Fail(AuthError.InvalidRefreshToken, SessionExpiredMessage);
        }

        token.RevokedAt = Now();
        return AuthResult<AuthResponse>.Ok(await IssueTokensAsync(token.User, access, token.ActiveRole, cancellationToken));
    }

    public async Task<AuthResult<AuthResponse>> SwitchRoleAsync(
        string userId, string refreshToken, string role, CancellationToken cancellationToken = default)
    {
        var stored = await FindUsableRefreshTokenAsync(refreshToken, cancellationToken);
        if (stored.Error is { } error || stored.Token!.UserId != userId)
        {
            return AuthResult<AuthResponse>.Fail(AuthError.InvalidRefreshToken, SessionExpiredMessage);
        }

        var token = stored.Token;
        var access = await ResolveAccessAsync(token.User, cancellationToken);
        if (access is null)
        {
            return AuthResult<AuthResponse>.Fail(AuthError.InvalidRefreshToken, SessionExpiredMessage);
        }
        if (!access.Roles.Contains(role))
        {
            return AuthResult<AuthResponse>.Fail(AuthError.Forbidden, "Bu role geçme yetkiniz yok.");
        }

        token.RevokedAt = Now();
        await audit.LogAsync(AuditActions.RoleSwitched, userId, details: role, cancellationToken: cancellationToken);
        return AuthResult<AuthResponse>.Ok(await IssueTokensAsync(token.User, access, role, cancellationToken));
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
        var access = user is null ? null : await ResolveAccessAsync(user, cancellationToken);
        return user is null || access is null
            ? AuthResult<UserInfo>.Fail(AuthError.UserNotFound, "Kullanıcı bulunamadı.")
            : AuthResult<UserInfo>.Ok(BuildUserInfo(user, access, requestedRole: null));
    }

    public async Task<AuthResult<AuthResponse>> AcceptKvkkNoticeAsync(
        string userId, KvkkConsentRequest request, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId);
        var access = user is null ? null : await ResolveAccessAsync(user, cancellationToken);
        if (user is null || access is null)
        {
            return AuthResult<AuthResponse>.Fail(AuthError.UserNotFound, "Kullanıcı bulunamadı.");
        }

        // Rıza vermeden sisteme girilmez (9.3, kullanıcı kararı): rolün tüm maddeleri işaretli olmalı
        var isStudent = access.Roles.Contains(Roles.Student);
        var missing = KvkkConsentRules.Missing(isStudent, request.AcceptedItems);
        if (missing.Count > 0)
        {
            return AuthResult<AuthResponse>.Fail(AuthError.ValidationFailed,
                $"Sistemi kullanabilmek için tüm maddeleri onaylamanız gerekiyor ({missing.Count} madde eksik).");
        }

        var version = kvkkNoticeProvider.GetNotice().Version;
        var now = Now();
        foreach (var item in KvkkConsentRules.ItemsFor(isStudent))
        {
            db.ConsentRecords.Add(new ConsentRecord
            {
                UserId = user.Id,
                StudentId = isStudent ? user.StudentId : null,
                Kind = item.Kind,
                Version = version,
                Granted = true,
                OccurredAt = now
            });
        }
        await db.SaveChangesAsync(cancellationToken);

        user.KvkkConsentVersion = version;
        user.KvkkConsentAt = now;
        await userManager.UpdateAsync(user);

        var kinds = string.Join(", ", KvkkConsentRules.ItemsFor(isStudent).Select(i => i.Kind));
        await audit.LogAsync(AuditActions.KvkkConsentGiven, user.Id, details: $"Sürüm {version}; maddeler: {kinds}",
            cancellationToken: cancellationToken);
        return AuthResult<AuthResponse>.Ok(await IssueTokensAsync(user, access, requestedRole: null, cancellationToken));
    }

    /// <summary>E-postanın yerel veride karşılığı: öğrenci, danışman veya listedeki sistem yöneticisi.</summary>
    private async Task<Person?> FindPersonAsync(string email, LoginEmailKind kind, CancellationToken ct)
    {
        if (kind == LoginEmailKind.Student)
        {
            var student = await db.Students.AsNoTracking().Where(s => s.Email == email)
                .Select(s => new { s.Id, s.FirstName, s.LastName, s.Email }).FirstOrDefaultAsync(ct);
            return student is null ? null : new Person(student.Email, $"{student.FirstName} {student.LastName}", student.Id, null);
        }

        var advisor = await db.Advisors.AsNoTracking().Where(a => a.Email == email)
            .Select(a => new { a.Id, a.Title, a.FirstName, a.LastName, a.Email }).FirstOrDefaultAsync(ct);
        if (advisor is not null)
        {
            return new Person(advisor.Email, $"{advisor.Title} {advisor.FirstName} {advisor.LastName}", null, advisor.Id);
        }
        return IsSystemAdminEmail(email) ? new Person(email.ToLowerInvariant(), "Sistem Yöneticisi", null, null) : null;
    }

    /// <summary>
    /// Hesap; öğrenci/danışman kaydına bağlantısıyla, sistem yöneticisinde e-postayla bulunur. Böylece e-postası
    /// değişmiş eski hesaplar da (KVKK onayı, işlem kaydı) korunur. Yoksa şifresiz yeni hesap açılır.
    /// </summary>
    private async Task<AppUser> FindOrCreateUserAsync(Person person, CancellationToken ct)
    {
        var normalizedEmail = userManager.NormalizeEmail(person.Email);
        var user = person.StudentId is { } studentId ? await db.Users.SingleOrDefaultAsync(u => u.StudentId == studentId, ct)
            : person.AdvisorId is { } advisorId ? await db.Users.SingleOrDefaultAsync(u => u.AdvisorId == advisorId, ct)
            : await db.Users.SingleOrDefaultAsync(u => u.StudentId == null && u.AdvisorId == null && u.NormalizedEmail == normalizedEmail, ct);

        if (user is null)
        {
            user = new AppUser
            {
                UserName = person.Email, Email = person.Email, DisplayName = person.DisplayName,
                StudentId = person.StudentId, AdvisorId = person.AdvisorId, EmailConfirmed = true, LockoutEnabled = true
            };
            var created = await userManager.CreateAsync(user);   // şifresiz
            if (!created.Succeeded)
            {
                throw new InvalidOperationException("Hesap açılamadı: " + string.Join(", ", created.Errors.Select(e => e.Description)));
            }
            return user;
        }

        // Kullanıcı adı = güncel kurumsal e-posta; ad OBİS'teki gibi
        if (user.Email != person.Email || user.UserName != person.Email || user.DisplayName != person.DisplayName)
        {
            user.Email = person.Email;
            user.UserName = person.Email;
            user.DisplayName = person.DisplayName;
            await userManager.UpdateAsync(user);
        }
        return user;
    }

    /// <summary>
    /// Yerel veriden kullanıcının rolleri ve bölüm bilgisi. Kaydı OBİS'te pasif olan, kaydı silinmiş / yatay geçiş yapmış
    /// öğrenci veya hiçbir rolü kalmamış kullanıcı için null (giriş ve oturum yenileme yapılamaz).
    /// Hesaplanan roller veritabanındaki rol tablosuna da yazılır (raporlama ve inceleme için).
    /// </summary>
    private async Task<UserAccess?> ResolveAccessAsync(AppUser user, CancellationToken ct)
    {
        var isStudent = false;
        var isAdvisor = false;
        int? headOfDepartmentId = null;

        if (user.StudentId is { } studentId)
        {
            var student = await db.Students.AsNoTracking().Where(s => s.Id == studentId)
                .Select(s => new { s.IsActive, s.Status }).SingleOrDefaultAsync(ct);
            isStudent = student is { IsActive: true } && LoginRules.CanStudentLogIn(student.Status);
        }
        if (user.AdvisorId is { } advisorId)
        {
            isAdvisor = await db.Advisors.AnyAsync(a => a.Id == advisorId && a.IsActive, ct);
            if (isAdvisor)
            {
                headOfDepartmentId = await db.Departments.Where(d => d.HeadAdvisorId == advisorId)
                    .OrderBy(d => d.Id).Select(d => (int?)d.Id).FirstOrDefaultAsync(ct);
            }
        }
        var isSystemAdmin = user.StudentId is null && user.AdvisorId is null && IsSystemAdminEmail(user.Email);

        var roles = LoginRules.ComputeRoles(isStudent, isAdvisor, headOfDepartmentId is not null, isSystemAdmin);
        if (roles.Count == 0)
        {
            return null;
        }

        await StoreRolesAsync(user, roles, headOfDepartmentId);
        return new UserAccess(roles, headOfDepartmentId);
    }

    private async Task StoreRolesAsync(AppUser user, IReadOnlyList<string> roles, int? departmentId)
    {
        var current = await userManager.GetRolesAsync(user);
        var toRemove = current.Except(roles).ToList();
        var toAdd = roles.Except(current).ToList();
        if (toRemove.Count > 0)
        {
            await userManager.RemoveFromRolesAsync(user, toRemove);
        }
        if (toAdd.Count > 0)
        {
            await userManager.AddToRolesAsync(user, toAdd);
        }
        if (user.DepartmentId != departmentId)
        {
            user.DepartmentId = departmentId;
            await userManager.UpdateAsync(user);
        }
    }

    private async Task<AuthResponse> IssueTokensAsync(AppUser user, UserAccess access, string? requestedRole, CancellationToken cancellationToken)
    {
        var info = BuildUserInfo(user, access, requestedRole);
        var (accessToken, accessExpiresAt) = tokenService.CreateAccessToken(info);

        var now = Now();
        var refreshToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        var refreshExpiresAt = now.AddDays(options.Value.RefreshTokenDays);
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id, TokenHash = Hash(refreshToken), CreatedAt = now, ExpiresAt = refreshExpiresAt, ActiveRole = info.Roles[0]
        });
        await db.SaveChangesAsync(cancellationToken);

        return new AuthResponse(accessToken, accessExpiresAt, refreshToken, refreshExpiresAt, info);
    }

    /// <summary>
    /// Token'a yalnızca aktif rol ve o role ait kimlik yazılır: danışman görünümünde danışman Id'si, bölüm başkanı
    /// görünümünde bölüm Id'si. Böylece mevcut yetki kuralları tek role göre değişmeden çalışır.
    /// </summary>
    private UserInfo BuildUserInfo(AppUser user, UserAccess access, string? requestedRole)
    {
        var active = LoginRules.ResolveActiveRole(access.Roles, requestedRole)!;
        var kvkkRequired = user.KvkkConsentVersion != kvkkNoticeProvider.GetNotice().Version;
        return new UserInfo(user.Id, user.UserName!, user.DisplayName, [active], access.Roles,
            active == Roles.Student ? user.StudentId : null,
            active == Roles.Advisor ? user.AdvisorId : null,
            active == Roles.DepartmentAdmin ? access.DepartmentId : null,
            kvkkRequired);
    }

    /// <summary>Geçerli (süresi dolmamış, iptal edilmemiş) refresh token. İptal edilmiş token tekrar gelirse tüm oturumlar kapanır.</summary>
    private async Task<(RefreshToken? Token, AuthError? Error)> FindUsableRefreshTokenAsync(string refreshToken, CancellationToken ct)
    {
        var hash = Hash(refreshToken);
        var stored = await db.RefreshTokens.Include(t => t.User).SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored is null || stored.ExpiresAt <= Now())
        {
            return (null, AuthError.InvalidRefreshToken);
        }
        if (stored.RevokedAt is not null)
        {
            // Daha önce kullanılmış (iptal edilmiş) bir token tekrar geldi: çalınmış olabilir, tüm oturumları kapat
            await RevokeAllAsync(stored.UserId, ct);
            await audit.LogAsync(AuditActions.RefreshTokenReuseDetected, stored.UserId, cancellationToken: ct);
            return (null, AuthError.InvalidRefreshToken);
        }
        return (stored, null);
    }

    private bool IsSystemAdminEmail(string? email) =>
        email is not null && loginOptions.Value.SystemAdminEmails.Any(e => string.Equals(e.Trim(), email.Trim(), StringComparison.OrdinalIgnoreCase));

    private string StaffDomain => obisOptions.Value.StaffEmailDomain
        ?? throw new InvalidOperationException("Obis:StaffEmailDomain tanımlı değil.");

    private string StudentDomain => obisOptions.Value.StudentEmailDomain
        ?? throw new InvalidOperationException("Obis:StudentEmailDomain tanımlı değil.");

    private static AuthResult<AuthResponse> LockedOut() =>
        AuthResult<AuthResponse>.Fail(AuthError.LockedOut,
            $"Çok sayıda hatalı deneme nedeniyle hesabınız geçici olarak kilitlendi. {LockoutMinutes} dakika sonra tekrar deneyin.");

    private Task RevokeAllAsync(string userId, CancellationToken cancellationToken) =>
        db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, Now()), cancellationToken);

    private DateTime Now() => time.GetUtcNow().UtcDateTime;

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private sealed record Person(string Email, string DisplayName, int? StudentId, int? AdvisorId);

    private sealed record UserAccess(IReadOnlyList<string> Roles, int? DepartmentId);
}
