using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.Terms;

namespace OgrenciDanismanlik.Api.Controllers;

[Route("api/terms")]
public class TermsController(ITermCalendar termCalendar) : ApiControllerBase
{
    /// <summary>Güncel dönem (giriş yapmış her kullanıcı). Hiç dönem tanımlı değilse 204.</summary>
    [HttpGet("current")]
    [ProducesResponseType<CurrentTerm>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Current(CancellationToken cancellationToken)
    {
        var term = await termCalendar.GetCurrentTermInfoAsync(cancellationToken);
        return term is null ? NoContent() : Ok(term);
    }
}
