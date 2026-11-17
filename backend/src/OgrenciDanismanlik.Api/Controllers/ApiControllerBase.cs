using Microsoft.AspNetCore.Mvc;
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

    /// <summary>Servis sonucunu HTTP yanıtına çevirir: 400 / 403 / 404 + Türkçe mesaj.</summary>
    protected ActionResult<T> FromResult<T>(ServiceResult<T> result)
    {
        if (result.Succeeded)
        {
            return Ok(result.Value);
        }

        var status = result.Error switch
        {
            ServiceError.Forbidden => StatusCodes.Status403Forbidden,
            ServiceError.NotFound => StatusCodes.Status404NotFound,
            _ => StatusCodes.Status400BadRequest
        };
        var problem = new ProblemDetails
        {
            Status = status,
            Title = result.Message,
            Extensions = { ["code"] = result.Error.ToString() }
        };
        return new ObjectResult(problem) { StatusCode = status };
    }
}
