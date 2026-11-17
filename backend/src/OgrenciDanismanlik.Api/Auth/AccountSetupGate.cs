using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.Auth;

namespace OgrenciDanismanlik.Api.Auth;

/// <summary>Şifre değişikliği / KVKK onayı bekleyen kullanıcının da erişebileceği endpoint'leri işaretler.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AllowDuringAccountSetupAttribute : Attribute
{
    /// <summary>
    /// false ise şifre değişikliği bekleyen kullanıcı bu endpoint'i çağıramaz. KVKK onayı için kullanılır:
    /// sıra her zaman önce şifre değişikliği, sonra KVKK onayıdır.
    /// </summary>
    public bool AllowWhilePasswordChangeRequired { get; set; } = true;
}

/// <summary>
/// "Hesap kapısı": kullanıcının şifresini değiştirmesi veya KVKK metnini onaylaması gerekiyorsa,
/// [AllowDuringAccountSetup] ile işaretlenmemiş tüm endpoint'lere erişimi 403 ile engeller.
/// Sıra sunucuda zorunludur: önce şifre değişikliği, sonra KVKK onayı.
/// Kontrol sunucuda yapılır; arayüzün bunu atlaması güvenliği etkilemez.
/// </summary>
public class AccountSetupGateMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var user = context.User;
        if (user.Identity?.IsAuthenticated == true)
        {
            var allowed = context.GetEndpoint()?.Metadata.GetMetadata<AllowDuringAccountSetupAttribute>();

            if (user.HasClaim(AppClaimTypes.PasswordChangeRequired, "true") && allowed is not { AllowWhilePasswordChangeRequired: true })
            {
                await WriteForbiddenAsync(context, "password_change_required", "Devam etmek için şifrenizi değiştirmeniz gerekiyor.");
                return;
            }
            if (user.HasClaim(AppClaimTypes.KvkkConsentRequired, "true") && allowed is null)
            {
                await WriteForbiddenAsync(context, "kvkk_consent_required", "Devam etmek için KVKK aydınlatma metnini onaylamanız gerekiyor.");
                return;
            }
        }

        await next(context);
    }

    private static Task WriteForbiddenAsync(HttpContext context, string code, string detail)
    {
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = "Hesap kurulumu tamamlanmalı",
            Detail = detail,
            Extensions = { ["code"] = code }
        };
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return context.Response.WriteAsJsonAsync(problem, (System.Text.Json.JsonSerializerOptions?)null, "application/problem+json");
    }
}
