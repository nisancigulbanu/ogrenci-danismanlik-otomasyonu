using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Documents;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Application.InfoForms;

/// <summary>Yüklenen fotoğraf (API'nin multipart dosyasından).</summary>
public sealed record PhotoUpload(long Length, Stream Content);

/// <summary>Okunacak fotoğraf: içerik ve tür (sunucuda imzadan belirlenmiş).</summary>
public sealed record PhotoFile(Stream Content, string ContentType);

/// <summary>Kaydedilen fotoğrafın meta bilgisi.</summary>
public sealed record PhotoInfo(DateTime UploadedAt, long SizeBytes);

/// <summary>Fotoğraf kuralları (5.6): yalnızca JPG/PNG, içerikten denetlenir; en fazla 2 MB.</summary>
public static class PhotoRules
{
    public const long MaxBytes = 2 * 1024 * 1024;

    /// <summary>Boyut ve dosya imzası denetimi; uygunsa null.</summary>
    public static string? Validate(long sizeBytes, DocumentFileKind? detected)
    {
        if (sizeBytes <= 0)
        {
            return "Fotoğraf dosyası boş.";
        }
        if (sizeBytes > MaxBytes)
        {
            return "Fotoğraf en fazla 2 MB olabilir.";
        }
        if (detected is not (DocumentFileKind.Jpeg or DocumentFileKind.Png))
        {
            return "Fotoğraf JPG veya PNG biçiminde olmalıdır.";
        }
        return null;
    }
}

public interface IPhotoService
{
    Task<ServiceResult<PhotoInfo>> UploadMineAsync(PhotoUpload upload, CancellationToken cancellationToken = default);
    Task<ServiceResult<bool>> DeleteMineAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<PhotoFile>> OpenMineAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<PhotoFile>> OpenForStudentAsync(int studentId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Öğrenci fotoğrafı (5.6). Yalnızca öğrenci yükler/siler; öğrencinin kendisi, aktif danışmanı ve bölüm başkanı görür
/// (erişim IStudentAccessPolicy'den geçer; danışman/başkan görüntülemesi kayda geçer). Sistem yöneticisi göremez.
/// Dosyalar belgelerle aynı korumalı depoda (IDocumentStorage) durur; hiçbir klasör dışarıya açık değildir.
/// </summary>
public class PhotoService(
    IApplicationDbContext db,
    IDocumentStorage storage,
    IStudentAccessPolicy accessPolicy,
    ICurrentUser currentUser,
    IAuditLogger audit,
    IAppClock clock) : IPhotoService
{
    public async Task<ServiceResult<PhotoInfo>> UploadMineAsync(PhotoUpload upload, CancellationToken cancellationToken = default)
    {
        if (CurrentStudentId() is not { } studentId)
        {
            return ServiceResult<PhotoInfo>.Fail(ServiceError.Forbidden, "Fotoğrafı yalnızca öğrencinin kendisi yükleyebilir.");
        }

        // Tür uzantıdan değil dosyanın ilk baytlarından bulunur (belgelerdeki gibi)
        var header = new byte[DocumentRules.HeaderLength];
        var read = await upload.Content.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);
        var kind = DocumentRules.DetectFileKind(header.AsSpan(0, read));
        if (PhotoRules.Validate(upload.Length, kind) is { } error)
        {
            return ServiceResult<PhotoInfo>.Fail(ServiceError.Validation, error);
        }
        upload.Content.Seek(0, SeekOrigin.Begin);

        var (storedName, written) = await storage.SaveAsync(upload.Content, cancellationToken);
        if (written != upload.Length || written > PhotoRules.MaxBytes)
        {
            storage.Delete(storedName);
            return ServiceResult<PhotoInfo>.Fail(ServiceError.Validation, "Fotoğraf eksik veya hatalı alındı. Lütfen tekrar yükleyin.");
        }

        var photo = await db.StudentPhotos.SingleOrDefaultAsync(p => p.StudentId == studentId, cancellationToken);
        var oldStoredName = photo?.StoredName;
        if (photo is null)
        {
            photo = new StudentPhoto { StudentId = studentId, StoredName = storedName, ContentType = "" };
            db.StudentPhotos.Add(photo);
        }
        photo.StoredName = storedName;
        photo.ContentType = DocumentRules.ContentTypeOf(kind!.Value);
        photo.SizeBytes = written;
        photo.UploadedAt = clock.UtcNow;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Kayıt başarısızsa yeni dosya diskte sahipsiz kalmasın
            storage.Delete(storedName);
            throw;
        }
        // Eski dosya ancak yeni kayıt kalıcı olduktan sonra silinir
        if (oldStoredName is not null)
        {
            storage.Delete(oldStoredName);
        }
        return ServiceResult<PhotoInfo>.Ok(new PhotoInfo(photo.UploadedAt, photo.SizeBytes));
    }

    public async Task<ServiceResult<bool>> DeleteMineAsync(CancellationToken cancellationToken = default)
    {
        if (CurrentStudentId() is not { } studentId)
        {
            return ServiceResult<bool>.Fail(ServiceError.Forbidden, "Fotoğrafı yalnızca öğrencinin kendisi silebilir.");
        }
        var photo = await db.StudentPhotos.SingleOrDefaultAsync(p => p.StudentId == studentId, cancellationToken);
        if (photo is null)
        {
            return ServiceResult<bool>.Fail(ServiceError.NotFound, "Yüklenmiş bir fotoğraf yok.");
        }
        db.StudentPhotos.Remove(photo);
        await db.SaveChangesAsync(cancellationToken);
        storage.Delete(photo.StoredName);
        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<PhotoFile>> OpenMineAsync(CancellationToken cancellationToken = default)
    {
        if (CurrentStudentId() is not { } studentId)
        {
            return ServiceResult<PhotoFile>.Fail(ServiceError.Forbidden, "Bu fotoğrafı görme yetkiniz yok.");
        }
        return await OpenAsync(studentId, cancellationToken);
    }

    public async Task<ServiceResult<PhotoFile>> OpenForStudentAsync(int studentId, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsInRole(Roles.Advisor) && !currentUser.IsInRole(Roles.DepartmentAdmin))
        {
            return ServiceResult<PhotoFile>.Fail(ServiceError.Forbidden, "Fotoğrafı yalnızca öğrencinin danışmanı ve bölüm yetkilisi görebilir.");
        }
        switch (await accessPolicy.CheckDetailAccessAsync(studentId, cancellationToken))
        {
            case StudentAccessResult.NotFound:
                return ServiceResult<PhotoFile>.Fail(ServiceError.NotFound, "Öğrenci bulunamadı.");
            case StudentAccessResult.Forbidden:
                return ServiceResult<PhotoFile>.Fail(ServiceError.Forbidden, "Bu öğrencinin bilgilerini görme yetkiniz yok.");
        }
        var result = await OpenAsync(studentId, cancellationToken);
        if (result.Succeeded)
        {
            await audit.LogAsync(AuditActions.StudentViewed, currentUser.UserId, nameof(Student), studentId.ToString(),
                details: "Fotoğraf", cancellationToken: cancellationToken);
        }
        return result;
    }

    private async Task<ServiceResult<PhotoFile>> OpenAsync(int studentId, CancellationToken cancellationToken)
    {
        var photo = await db.StudentPhotos.AsNoTracking().SingleOrDefaultAsync(p => p.StudentId == studentId, cancellationToken);
        var content = photo is null ? null : storage.OpenRead(photo.StoredName);
        return content is null
            ? ServiceResult<PhotoFile>.Fail(ServiceError.NotFound, "Fotoğraf yok.")
            : ServiceResult<PhotoFile>.Ok(new PhotoFile(content, photo!.ContentType));
    }

    private int? CurrentStudentId() => currentUser.IsInRole(Roles.Student) ? currentUser.StudentId : null;
}
