using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.InfoForms;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>
/// Öğrenci bilgi formu (5.4). Rol kontrolü burada kaba olarak yapılır; asıl kurallar (öğrenci yalnızca kendi formu,
/// aktif danışman / bölüm yetkilisi salt okunur) InfoFormService'tedir.
/// </summary>
public class InfoFormsController(IInfoFormService forms, IInfoFormPdfWriter pdf) : ApiControllerBase
{
    /// <summary>Giriş yapmış öğrencinin bilgi formu (henüz doldurulmadıysa fields boş döner).</summary>
    [HttpGet("api/student/info-form")]
    [Authorize(Roles = Roles.Student)]
    public async Task<ActionResult<InfoFormResponse>> GetMine(CancellationToken cancellationToken) =>
        FromResult(await forms.GetMineAsync(cancellationToken));

    /// <summary>
    /// Taslağı kaydeder (8.2, adım adım form): boş alan serbest, yalnızca biçim denetlenir. Form gönderilmişse tüm zorunlu
    /// alanlar istenir (taslağa düşmez). Hatalı alanlar "errors" içinde alan bazında döner.
    /// </summary>
    [HttpPut("api/student/info-form")]
    [Authorize(Roles = Roles.Student)]
    public async Task<ActionResult<InfoFormResponse>> SaveDraft(InfoFormDraftRequest request, CancellationToken cancellationToken) =>
        FromResult(await forms.SaveDraftMineAsync(request, cancellationToken));

    /// <summary>Formu gönderir (8.2): tüm zorunlu alanlar dolu ve doğruluk beyanı onaylı olmalı.</summary>
    [HttpPost("api/student/info-form/submit")]
    [Authorize(Roles = Roles.Student)]
    public async Task<ActionResult<InfoFormResponse>> Submit(InfoFormRequest request, CancellationToken cancellationToken) =>
        FromResult(await forms.SubmitMineAsync(request, cancellationToken));

    /// <summary>
    /// Burs satırı ekler (5.5). Form kaydından bağımsızdır: satır hemen kaydedilir, formun "Kaydet"i satırlara dokunmaz.
    /// KYK Bursu ve KYK Öğrenim Kredisi aynı anda bulunamaz.
    /// </summary>
    [HttpPost("api/student/scholarships")]
    [Authorize(Roles = Roles.Student)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<ActionResult<ScholarshipItem>> AddScholarship(ScholarshipRequest request, CancellationToken cancellationToken) =>
        FromCreatedResult(await forms.AddScholarshipAsync(request, cancellationToken), item => $"/api/student/scholarships/{item.Id}");

    /// <summary>Öğrencinin kendi burs satırını siler.</summary>
    [HttpDelete("api/student/scholarships/{id:int}")]
    [Authorize(Roles = Roles.Student)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<ActionResult> DeleteScholarship(int id, CancellationToken cancellationToken) =>
        FromNoContentResult(await forms.DeleteScholarshipAsync(id, cancellationToken));

    /// <summary>Öğrencinin bilgi formu, salt okunur (aktif danışmanı ve bölüm yetkilisi).</summary>
    [HttpGet("api/students/{studentId:int}/info-form")]
    [Authorize(Roles = $"{Roles.Advisor},{Roles.DepartmentAdmin}")]
    public async Task<ActionResult<InfoFormResponse>> GetForStudent(int studentId, CancellationToken cancellationToken) =>
        FromResult(await forms.GetForStudentAsync(studentId, cancellationToken));

    /// <summary>Öğrencinin kendi bilgi formu, fakülte formu (TF-ÖİŞL-13) düzeninde PDF.</summary>
    [HttpGet("api/student/info-form/pdf")]
    [Authorize(Roles = Roles.Student)]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "application/pdf")]
    public async Task<ActionResult> GetMinePdf(CancellationToken cancellationToken) =>
        Pdf(await forms.GetPdfDataMineAsync(cancellationToken));

    /// <summary>Öğrencinin bilgi formu PDF olarak (aktif danışmanı ve bölüm yetkilisi); indirme kayda geçer.</summary>
    [HttpGet("api/students/{studentId:int}/info-form/pdf")]
    [Authorize(Roles = $"{Roles.Advisor},{Roles.DepartmentAdmin}")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "application/pdf")]
    public async Task<ActionResult> GetPdfForStudent(int studentId, CancellationToken cancellationToken) =>
        Pdf(await forms.GetPdfDataForStudentAsync(studentId, cancellationToken));

    private ActionResult Pdf(ServiceResult<InfoFormPdfData> result)
    {
        if (!result.Succeeded)
        {
            return FromResult(result).Result!;
        }
        var data = result.Value!;
        // Kişisel veri: tarayıcı/ara sunucu önbelleğinde kalmasın
        Response.Headers.CacheControl = "private, no-store";
        return File(pdf.Write(data), "application/pdf", $"ogrenci-bilgi-formu-{data.StudentNumber}.pdf");
    }

    /// <summary>81 il (plaka kodu ve ad); formdaki il seçimleri ve filtreler için.</summary>
    [HttpGet("api/reference/provinces")]
    public ActionResult<IReadOnlyList<ProvinceItem>> Provinces() => Ok(Application.InfoForms.Provinces.All);

    /// <summary>Ülkeler ve seçilebilir şehirleri (Türkiye başta; Türkiye için iller ayrı uçtan gelir); "ailenin yaşadığı yer" için.</summary>
    [HttpGet("api/reference/countries")]
    public ActionResult<IReadOnlyList<CountryItem>> Countries() => Ok(Application.InfoForms.Countries.All);
}
