using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.Scholarships;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>Burs (yemek bursu) puanlaması ve ayarları (5.7). Asıl kurallar ScholarshipScoreService ve ScholarshipScoring'dedir.</summary>
public class ScholarshipScoringController(IScholarshipScoreService scoring) : ApiControllerBase
{
    /// <summary>Öğrencinin burs puanı, kategori kategori döküm (aktif danışman ve bölüm yetkilisi).</summary>
    [HttpGet("api/students/{studentId:int}/scholarship-score")]
    [Authorize(Roles = $"{Roles.Advisor},{Roles.DepartmentAdmin}")]
    public async Task<ActionResult<ScholarshipScore>> Score(int studentId, CancellationToken cancellationToken) =>
        FromResult(await scoring.GetScoreAsync(studentId, cancellationToken));

    /// <summary>Bölümün puanlama ayarları (kayıt yoksa varsayılanlar).</summary>
    [HttpGet("api/settings/scholarship-scoring")]
    [Authorize(Roles = Roles.DepartmentAdmin)]
    public async Task<ActionResult<ScholarshipScoringSettingsResponse>> GetSettings(CancellationToken cancellationToken) =>
        FromResult(await scoring.GetSettingsAsync(cancellationToken));

    /// <summary>Ayarları kaydeder; puanlar bir sonraki görüntülemede yeni ayarlarla hesaplanır.</summary>
    [HttpPut("api/settings/scholarship-scoring")]
    [Authorize(Roles = Roles.DepartmentAdmin)]
    public async Task<ActionResult<ScholarshipScoringSettingsResponse>> UpdateSettings(ScholarshipScoringConfig settings, CancellationToken cancellationToken) =>
        FromResult(await scoring.UpdateSettingsAsync(settings, cancellationToken));
}
