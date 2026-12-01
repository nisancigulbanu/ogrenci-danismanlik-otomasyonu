using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.Settings;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>Bölüm ayarları: GANO uyarı eşiği ve mezuniyet AKTS'si. Yalnızca bölüm yetkilisi, kendi bölümü için.</summary>
[Authorize(Roles = Roles.DepartmentAdmin)]
public class DepartmentSettingsController(IDepartmentSettingsService settings) : ApiControllerBase
{
    /// <summary>Bölümün ayarları (kayıt yoksa varsayılanlar).</summary>
    [HttpGet("api/settings/department")]
    public async Task<ActionResult<DepartmentSettingsDto>> Get(CancellationToken cancellationToken) =>
        FromResult(await settings.GetAsync(cancellationToken));

    /// <summary>Ayarları kaydeder ve bölümün uyarılarını hemen yeniden değerlendirir.</summary>
    [HttpPut("api/settings/department")]
    public async Task<ActionResult<DepartmentSettingsUpdateResult>> Update(DepartmentSettingsRequest request, CancellationToken cancellationToken) =>
        FromResult(await settings.UpdateAsync(request, cancellationToken));
}
