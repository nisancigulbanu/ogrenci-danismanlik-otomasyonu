using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>
/// Bölüm başkanına döneme göre danışman görüşme saatleri (8.5): ekran, Excel ve PDF aynı veriden. Yalnızca bölüm
/// yetkilisi, kendi bölümü; salt okunur. Dönem (academicYear + season) verilmezse güncel dönem.
/// </summary>
[Authorize(Roles = Roles.DepartmentAdmin)]
public class DepartmentAvailabilityController(
    IDepartmentAvailabilityService availability,
    IDepartmentAvailabilityExcelWriter excel,
    IDepartmentAvailabilityPdfWriter pdf,
    IAppClock clock) : ApiControllerBase
{
    private const string XlsxContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    /// <summary>Bölümün aktif danışmanlarının seçilen dönemdeki haftalık görüşme saatleri ve seçilebilir dönemler.</summary>
    [HttpGet("api/department/availability")]
    public async Task<ActionResult<DepartmentAvailability>> Get(
        [FromQuery] string? academicYear, [FromQuery] TermSeason? season, CancellationToken cancellationToken) =>
        FromResult(await availability.GetAsync(academicYear, season, cancellationToken));

    /// <summary>Aynı tablo Excel (format=xlsx, varsayılan) ya da PDF (format=pdf) olarak; dışa aktarma kayda geçer.</summary>
    [HttpGet("api/department/availability/export")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, XlsxContentType, "application/pdf")]
    public async Task<ActionResult> Export(
        [FromQuery] string? academicYear, [FromQuery] TermSeason? season, CancellationToken cancellationToken,
        [FromQuery] AvailabilityExportFormat format = AvailabilityExportFormat.Xlsx)
    {
        var result = await availability.ExportAsync(academicYear, season, format, cancellationToken);
        if (!result.Succeeded)
        {
            return FromResult(result).Result!;
        }
        var data = result.Value!;
        var now = clock.LocalNow;
        var name = $"gorusme-saatleri-{data.AcademicYear}-{(data.Season == TermSeason.Fall ? "guz" : "bahar")}";
        Response.Headers.CacheControl = "private, no-store";
        return format == AvailabilityExportFormat.Pdf
            ? File(pdf.Write(data, now), "application/pdf", $"{name}.pdf")
            : File(excel.Write(data, now), XlsxContentType, $"{name}.xlsx");
    }
}
