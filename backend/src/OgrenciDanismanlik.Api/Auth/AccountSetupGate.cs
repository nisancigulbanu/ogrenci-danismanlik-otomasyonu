using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.Auth;

namespace OgrenciDanismanlik.Api.Auth;

/// <summary>KVKK onayı bekleyen kullanıcının da erişebileceği endpoint'leri işaretler.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AllowDuringAccountSetupAttribute : Attribute;

/// <summary>
/// "Hesap kapısı": kullanıcı KVKK aydınlatma metnini onaylamadıysa [AllowDuringAccountSetup] ile işaretlenmemiş
/// tüm endpoint'lere erişimi 403 ile engeller. Şifre uygulamada tutulmadığı için (doğrulama OBİS'te)
/// şifre değiştirme adımı yoktur. Kontrol sunucuda yapılır; arayüzün bunu atlaması güvenliği etkilemez.
/// </summary>
public class AccountSetupGateMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var user = context.User;
        if (user.Identity?.IsAuthenticated == true)
        {
            var allowed = context.GetEndpoint()?.Metadata.GetMetadata<AllowDuringAccountSetupAttribute>();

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
