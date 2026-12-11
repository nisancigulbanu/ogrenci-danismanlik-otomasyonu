using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.Obis;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>
/// OBİS bağlantı ayarları (9.2): servis adresi, API anahtarı, birim kodları, istekler arası bekleme ve zaman aşımı.
/// Bölüm başkanı ve sistem yöneticisi görür ve değiştirir. Adres yalnızca izinli sunuculardan biri olabilir.
/// </summary>
[Authorize(Roles = $"{Roles.DepartmentAdmin},{Roles.SystemAdmin}")]
[Route("api/settings/obis-connection")]
public class ObisConnectionController(IObisConnectionService service) : ApiControllerBase
{
    /// <summary>Geçerli ayarlar (panelde kayıt yoksa ayar dosyasındakiler). API anahtarı dönmez.</summary>
    [HttpGet]
    public async Task<ActionResult<ObisConnectionDto>> Get(CancellationToken cancellationToken) =>
        FromResult(await service.GetAsync(cancellationToken));

    /// <summary>Ayarları kaydeder; sonraki senkronizasyon ve girişler yeni adresi kullanır.</summary>
    [HttpPut]
    public async Task<ActionResult<ObisConnectionDto>> Update(ObisConnectionRequest request, CancellationToken cancellationToken) =>
        FromResult(await service.UpdateAsync(request, cancellationToken));

    /// <summary>Kaydetmeden bağlantıyı sınar: servisin "health" ucuna tek istek (şifre ya da kişi verisi gönderilmez).</summary>
    [HttpPost("test")]
    public async Task<ActionResult<ObisConnectionTestResult>> Test(ObisConnectionTestRequest request, CancellationToken cancellationToken) =>
        FromResult(await service.TestAsync(request, cancellationToken));
}
