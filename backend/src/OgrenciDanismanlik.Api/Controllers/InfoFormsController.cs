using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.InfoForms;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>
/// Öğrenci bilgi formu (5.4). Rol kontrolü burada kaba olarak yapılır; asıl kurallar (öğrenci yalnızca kendi formu,
/// aktif danışman / bölüm yetkilisi salt okunur) InfoFormService'tedir.
/// </summary>
public class InfoFormsController(IInfoFormService forms) : ApiControllerBase
{
    /// <summary>Giriş yapmış öğrencinin bilgi formu (henüz doldurulmadıysa fields boş döner).</summary>
    [HttpGet("api/student/info-form")]
    [Authorize(Roles = Roles.Student)]
    public async Task<ActionResult<InfoFormResponse>> GetMine(CancellationToken cancellationToken) =>
        FromResult(await forms.GetMineAsync(cancellationToken));

    /// <summary>Formu kaydeder (ilk kez ya da güncelleme). Hatalı alanlar "errors" içinde alan bazında döner.</summary>
    [HttpPut("api/student/info-form")]
    [Authorize(Roles = Roles.Student)]
    public async Task<ActionResult<InfoFormResponse>> SaveMine(InfoFormRequest request, CancellationToken cancellationToken) =>
        FromResult(await forms.SaveMineAsync(request, cancellationToken));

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

    /// <summary>81 il (plaka kodu ve ad); formdaki il seçimleri ve filtreler için.</summary>
    [HttpGet("api/reference/provinces")]
    public ActionResult<IReadOnlyList<ProvinceItem>> Provinces() => Ok(Application.InfoForms.Provinces.All);
}
