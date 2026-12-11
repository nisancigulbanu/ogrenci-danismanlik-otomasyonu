using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Api.Auth;
using OgrenciDanismanlik.Application.Auth;
using OgrenciDanismanlik.Application.Common;

namespace OgrenciDanismanlik.Api.Controllers;

[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    /// <summary>Giriş yapmış kullanıcının Id'si (token'daki "sub").</summary>
    protected string CurrentUserId =>
        User.FindFirst(AppClaimTypes.UserId)?.Value ?? throw new InvalidOperationException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Servis sonucunu HTTP yanıtına çevirir; hatalar Türkçe mesajlı ProblemDetails olarak döner.</summary>
    protected ActionResult<T> FromResult<T>(AuthResult<T> result)
    {
        if (result.Succeeded)
        {
            return Ok(result.Value);
        }

        var status = result.Error switch
        {
            AuthError.InvalidCredentials or AuthError.InvalidRefreshToken => StatusCodes.Status401Unauthorized,
            AuthError.LockedOut => StatusCodes.Status423Locked,
            AuthError.InactiveAccount or AuthError.Forbidden => StatusCodes.Status403Forbidden,
            AuthError.UserNotFound => StatusCodes.Status404NotFound,
            AuthError.ServiceUnavailable => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status400BadRequest
        };

        var problem = new ProblemDetails
        {
            Status = status,
            Title = string.Join(" ", result.Messages),
            Extensions = { ["code"] = result.Error.ToString(), ["messages"] = result.Messages }
        };
        return new ObjectResult(problem) { StatusCode = status };
    }

    /// <summary>
    /// Token üreten işlemlerin sonucu. Web istemcisinde refresh token httpOnly cookie'ye yazılır ve gövdeden çıkarılır.
    /// rememberMe verilmezse mevcut cookie'nin kalıcılığı korunur.
    /// </summary>
    protected ActionResult<AuthResponse> FromAuthResult(AuthResult<AuthResponse> result, bool? rememberMe = null)
    {
        if (result.Succeeded && WebAuthCookies.IsWebClient(Request))
        {
            var auth = result.Value!;
            WebAuthCookies.Write(Response, auth.RefreshToken!, auth.RefreshTokenExpiresAt,
                rememberMe ?? WebAuthCookies.ReadPersistent(Request));
            return Ok(auth with { RefreshToken = null });
        }
        return FromResult(result);
    }

    /// <summary>Servis sonucunu HTTP yanıtına çevirir: 400 / 403 / 404 / 409 + Türkçe mesaj.</summary>
    protected ActionResult<T> FromResult<T>(ServiceResult<T> result) =>
        result.Succeeded ? Ok(result.Value) : ServiceProblem(result);

    /// <summary>Kayıt oluşturan işlemler: başarılıysa 201 Created + oluşan kaydın adresi.</summary>
    protected ActionResult<T> FromCreatedResult<T>(ServiceResult<T> result, Func<T, string> location) =>
        result.Succeeded ? Created(location(result.Value!), result.Value) : ServiceProblem(result);

    /// <summary>Gövde döndürmeyen işlemler (ör. silme): başarılıysa 204 No Content.</summary>
    protected ActionResult FromNoContentResult<T>(ServiceResult<T> result) =>
        result.Succeeded ? NoContent() : ServiceProblem(result);

    protected static ObjectResult ServiceProblem<T>(ServiceResult<T> result)
    {
        var status = result.Error switch
        {
            ServiceError.Forbidden => StatusCodes.Status403Forbidden,
            ServiceError.NotFound => StatusCodes.Status404NotFound,
            ServiceError.Conflict => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest
        };
        var problem = new ProblemDetails
        {
            Status = status,
            Title = result.Message,
            Extensions = { ["code"] = result.Error.ToString() }
        };
        if (result.FieldErrors is { Count: > 0 } fieldErrors)
        {
            problem.Extensions["errors"] = fieldErrors;
        }
        return new ObjectResult(problem) { StatusCode = status };
    }
}
