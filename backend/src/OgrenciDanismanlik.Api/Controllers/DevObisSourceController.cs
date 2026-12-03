using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Infrastructure.Obis;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>Seçilebilir OBİS kaynağı.</summary>
public sealed record ObisSourceOptionResponse(string Key, string Label, string BaseUrl);

/// <summary>Seçili kaynak ve veritabanının durumu. Ready: o kaynağın verisi yüklü (giriş yapılabilir).</summary>
public sealed record ObisSourceResponse(
    string Current, IReadOnlyList<ObisSourceOptionResponse> Options, bool Ready, int Students, string? Message);

public sealed record SelectObisSourceRequest(string Source);

/// <summary>
/// YALNIZCA GELİŞTİRME VE DENEME (7.2): giriş ekranından OBİS kaynağının seçilmesi (sahte OBİS servisi / okulun test
/// servisi). Uç yalnızca Development ortamında ve Obis:SourceSwitch:Enabled açıkken vardır; aksi halde 404 döner.
/// Giriş ekranında kullanıldığı için anonimdir. Kaynak değişince uygulama o kaynağın veritabanına geçer, önceki
/// kaynakta alınmış oturumlar geçersiz olur; veritabanı boşsa senkronizasyon (okul servisine istekler) burada çalışır.
/// </summary>
[Route("api/dev/obis-source")]
[AllowAnonymous]
public class DevObisSourceController(
    IObisSourceSelector selector, ObisSourceSwitcher switcher, IWebHostEnvironment environment) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<ObisSourceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ObisSourceResponse>> Get(CancellationToken cancellationToken)
    {
        if (!IsAvailable)
        {
            return NotFound();
        }
        return ToResponse(await switcher.GetStatusAsync(cancellationToken));
    }

    [HttpPut]
    [ProducesResponseType<ObisSourceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ObisSourceResponse>> Select(SelectObisSourceRequest request, CancellationToken cancellationToken)
    {
        if (!IsAvailable)
        {
            return NotFound();
        }
        if (string.IsNullOrWhiteSpace(request.Source) || !selector.Options.ContainsKey(request.Source))
        {
            return Problem(title: "Bilinmeyen OBİS kaynağı.", statusCode: StatusCodes.Status400BadRequest);
        }
        return ToResponse(await switcher.SwitchAsync(request.Source, cancellationToken));
    }

    private bool IsAvailable => selector.Enabled && environment.IsDevelopment();

    private ObisSourceResponse ToResponse(ObisSourceStatus status) => new(
        status.Key,
        selector.Options.Select(o => new ObisSourceOptionResponse(o.Key, o.Value.Label, o.Value.BaseUrl)).ToList(),
        status.Ready, status.Students, status.Message);
}
