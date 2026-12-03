using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using OgrenciDanismanlik.Application.Auth;
using OgrenciDanismanlik.Infrastructure.Obis;

namespace OgrenciDanismanlik.Api.Auth;

public class JwtTokenService(IOptions<AuthOptions> options, TimeProvider time, IObisSourceSelector obisSource) : ITokenService
{
    /// <summary>
    /// Geliştirmede seçilebilen OBİS kaynağı (Obis:SourceSwitch): token hangi kaynağın veritabanında üretildiyse onu taşır.
    /// Kaynak değişince eski token'lar reddedilir; aksi halde bir veritabanındaki kullanıcı Id'si diğerinde başka birine denk gelebilir.
    /// </summary>
    public const string ObisSourceClaim = "obis_src";

    public (string Token, DateTime ExpiresAt) CreateAccessToken(UserInfo user)
    {
        var settings = options.Value;
        var expiresAt = time.GetUtcNow().UtcDateTime.AddMinutes(settings.AccessTokenMinutes);

        var claims = new List<Claim>
        {
            new(AppClaimTypes.UserId, user.Id),
            new(AppClaimTypes.UserName, user.UserName),
            new(AppClaimTypes.DisplayName, user.DisplayName),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };
        claims.AddRange(user.Roles.Select(role => new Claim(AppClaimTypes.Role, role)));
        if (user.StudentId is { } studentId)
        {
            claims.Add(new Claim(AppClaimTypes.StudentId, studentId.ToString()));
        }
        if (user.AdvisorId is { } advisorId)
        {
            claims.Add(new Claim(AppClaimTypes.AdvisorId, advisorId.ToString()));
        }
        if (user.DepartmentId is { } departmentId)
        {
            claims.Add(new Claim(AppClaimTypes.DepartmentId, departmentId.ToString()));
        }
        if (obisSource.CurrentKey is { } source)
        {
            claims.Add(new Claim(ObisSourceClaim, source));
        }
        if (user.KvkkConsentRequired)
        {
            claims.Add(new Claim(AppClaimTypes.KvkkConsentRequired, "true"));
        }

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            Subject = new ClaimsIdentity(claims),
            Expires = expiresAt,
            SigningCredentials = new SigningCredentials(CreateSigningKey(settings), SecurityAlgorithms.HmacSha256)
        });
        return (token, expiresAt);
    }

    public static SymmetricSecurityKey CreateSigningKey(AuthOptions settings)
    {
        var bytes = Encoding.UTF8.GetBytes(settings.SigningKey);
        if (bytes.Length < 32)
        {
            throw new InvalidOperationException(
                "Jwt:SigningKey en az 32 karakter olmalı. Geliştirmede user-secrets ile ayarlayın (bkz. README).");
        }
        return new SymmetricSecurityKey(bytes);
    }
}
