using OgrenciDanismanlik.Application.Auth;
using OgrenciDanismanlik.Application.Common;

namespace OgrenciDanismanlik.Api.Auth;

/// <summary>Giriş yapmış kullanıcının bilgilerini access token'daki claim'lerden okur.</summary>
public class HttpCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private System.Security.Claims.ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public string? UserId => Principal?.FindFirst(AppClaimTypes.UserId)?.Value;

    public IReadOnlyList<string> Roles =>
        Principal?.FindAll(AppClaimTypes.Role).Select(c => c.Value).ToList() ?? [];

    public int? StudentId => ReadInt(AppClaimTypes.StudentId);
    public int? AdvisorId => ReadInt(AppClaimTypes.AdvisorId);
    public int? DepartmentId => ReadInt(AppClaimTypes.DepartmentId);

    private int? ReadInt(string claimType) =>
        int.TryParse(Principal?.FindFirst(claimType)?.Value, out var value) ? value : null;
}
