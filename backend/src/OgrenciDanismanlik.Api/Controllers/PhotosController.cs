using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.InfoForms;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>Fotoğraf yükleme formu (multipart/form-data).</summary>
public sealed class PhotoUploadForm
{
    public IFormFile? File { get; set; }
}

/// <summary>
/// Öğrenci fotoğrafı (5.6). Fotoğraf hiçbir zaman statik bir adresten sunulmaz; her okuma bu uçlardan, giriş ve yetki
/// denetimiyle yapılır. Asıl kurallar (tür ve boyut, kimin görebileceği) PhotoService'tedir.
/// </summary>
public class PhotosController(IPhotoService photos) : ApiControllerBase
{
    /// <summary>Fotoğraf yükler ya da değiştirir (JPG/PNG, en fazla 2 MB; tür dosyanın içeriğinden denetlenir).</summary>
    [HttpPut("api/student/photo")]
    [Authorize(Roles = Roles.Student)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(PhotoRules.MaxBytes + 512 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = PhotoRules.MaxBytes + 512 * 1024)]
    public async Task<ActionResult<PhotoInfo>> Upload([FromForm] PhotoUploadForm form, CancellationToken cancellationToken)
    {
        if (form.File is null)
        {
            return FromResult(ServiceResult<PhotoInfo>.Fail(ServiceError.Validation, "Yüklenecek fotoğrafı seçin."));
        }
        await using var content = form.File.OpenReadStream();
        return FromResult(await photos.UploadMineAsync(new PhotoUpload(form.File.Length, content), cancellationToken));
    }

    /// <summary>Öğrenci fotoğrafını kaldırır; dosya diskten de silinir.</summary>
    [HttpDelete("api/student/photo")]
    [Authorize(Roles = Roles.Student)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<ActionResult> Delete(CancellationToken cancellationToken) =>
        FromNoContentResult(await photos.DeleteMineAsync(cancellationToken));

    /// <summary>Giriş yapmış öğrencinin kendi fotoğrafı.</summary>
    [HttpGet("api/student/photo")]
    [Authorize(Roles = Roles.Student)]
    [ProducesResponseType<FileStreamResult>(StatusCodes.Status200OK, "image/jpeg")]
    public async Task<ActionResult> GetMine(CancellationToken cancellationToken) =>
        Photo(await photos.OpenMineAsync(cancellationToken));

    /// <summary>Öğrencinin fotoğrafı (aktif danışmanı ve bölüm yetkilisi); görüntüleme kayda geçer.</summary>
    [HttpGet("api/students/{studentId:int}/photo")]
    [Authorize(Roles = $"{Roles.Advisor},{Roles.DepartmentAdmin}")]
    [ProducesResponseType<FileStreamResult>(StatusCodes.Status200OK, "image/jpeg")]
    public async Task<ActionResult> GetForStudent(int studentId, CancellationToken cancellationToken) =>
        Photo(await photos.OpenForStudentAsync(studentId, cancellationToken));

    private ActionResult Photo(ServiceResult<PhotoFile> result)
    {
        if (!result.Succeeded)
        {
            return FromResult(result).Result!;
        }
        // Tür sunucuda imzadan belirlendi; tarayıcı tahmin etmesin. Kişisel veri: ortak önbelleklere yazılmasın.
        Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
        Response.Headers[HeaderNames.CacheControl] = "private, no-store";
        return File(result.Value!.Content, result.Value.ContentType);
    }
}
