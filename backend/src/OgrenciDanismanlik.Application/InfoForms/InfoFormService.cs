using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Documents;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Application.InfoForms;

public interface IInfoFormService
{
    Task<ServiceResult<InfoFormResponse>> GetMineAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<InfoFormResponse>> SaveDraftMineAsync(InfoFormDraftRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<InfoFormResponse>> SubmitMineAsync(InfoFormRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<InfoFormResponse>> GetForStudentAsync(int studentId, CancellationToken cancellationToken = default);
    Task<ServiceResult<ScholarshipItem>> AddScholarshipAsync(ScholarshipRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<bool>> DeleteScholarshipAsync(int id, CancellationToken cancellationToken = default);
    Task<ServiceResult<InfoFormPdfData>> GetPdfDataMineAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<InfoFormPdfData>> GetPdfDataForStudentAsync(int studentId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Öğrenci bilgi formu (5.4) ve burs satırları (5.5). Yetki kuralları:
/// - Formu ve burs satırlarını yalnızca öğrencinin kendisi yazar.
/// - Öğrencinin aktif danışmanı ve bölüm yetkilisi (kendi bölümü) salt okunur görür; erişim IStudentAccessPolicy'den geçer,
///   ret audit'e yazılır. Her görüntüleme "StudentViewed / Bilgi formu" olarak kayda geçer.
/// - Sistem yöneticisi formu göremez.
/// Burs satırları formdan bağımsız kaydedilir (ayrı uçlar): form yeniden kaydedilince satırlar hiçbir şekilde etkilenmez.
/// KVKK onayı (bilgi formu maddesi dahil) hesap kapısında zorunludur: onaylamayan kullanıcı bu uçlara ulaşamaz.
/// </summary>
public class InfoFormService(
    IApplicationDbContext db,
    IStudentAccessPolicy accessPolicy,
    ICurrentUser currentUser,
    IAuditLogger audit,
    IAppClock clock,
    IDocumentStorage storage) : IInfoFormService
{
    public async Task<ServiceResult<InfoFormResponse>> GetMineAsync(CancellationToken cancellationToken = default)
    {
        if (CurrentStudentId() is not { } studentId)
        {
            return Fail<InfoFormResponse>(ServiceError.Forbidden, "Bilgi formunu yalnızca öğrenci doldurabilir.");
        }
        var form = await db.StudentInfoForms.AsNoTracking().SingleOrDefaultAsync(f => f.StudentId == studentId, cancellationToken);
        return ServiceResult<InfoFormResponse>.Ok(await ToResponseAsync(studentId, form, canEdit: true, cancellationToken));
    }

    /// <summary>
    /// Taslak kaydı (8.2, adım adım formun "Kaydet ve devam et"i). Boş alan serbesttir; yalnızca biçim denetlenir.
    /// Gönderilmiş form taslağa düşmez: gönderilmiş formda bu uç da tüm zorunlu alanları ister (beyan bir kez, gönderirken).
    /// </summary>
    public async Task<ServiceResult<InfoFormResponse>> SaveDraftMineAsync(InfoFormDraftRequest request, CancellationToken cancellationToken = default)
    {
        if (await CheckOwnFormAsync() is { } denied)
        {
            return denied;
        }
        var studentId = CurrentStudentId()!.Value;
        var form = await db.StudentInfoForms.SingleOrDefaultAsync(f => f.StudentId == studentId, cancellationToken);
        var scholarshipCount = await db.StudentScholarships.CountAsync(s => s.StudentId == studentId, cancellationToken);

        var errors = form?.SubmittedAt is not null
            ? InfoFormRules.ValidateSubmit(new InfoFormRequest(request.Fields, DeclarationAccepted: true), scholarshipCount, clock.Today)
            : InfoFormRules.ValidateFormat(request.Fields, clock.Today);
        if (InfoFormRules.ScholarshipConflict(request.Fields, scholarshipCount) is { } conflict)
        {
            errors.TryAdd("receivesScholarship", conflict);
        }
        if (errors.Count > 0)
        {
            return ServiceResult<InfoFormResponse>.Invalid("Formda düzeltilmesi gereken alanlar var.", errors);
        }

        if (form is null)
        {
            form = new StudentInfoForm { StudentId = studentId };
            db.StudentInfoForms.Add(form);
        }
        form.UpdatedAt = clock.UtcNow;
        InfoFormRules.Apply(form, request.Fields);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<InfoFormResponse>.Ok(await ToResponseAsync(studentId, form, canEdit: true, cancellationToken));
    }

    /// <summary>
    /// Formu gönderme (8.2): tüm zorunlu alanlar dolu (%100), burs cevabı satırlarla tutarlı ve doğruluk beyanı onaylı olmalı.
    /// İlk gönderimde SubmittedAt yazılır; sonraki gönderimler (düzeltme) yalnızca UpdatedAt'i değiştirir.
    /// </summary>
    public async Task<ServiceResult<InfoFormResponse>> SubmitMineAsync(InfoFormRequest request, CancellationToken cancellationToken = default)
    {
        if (await CheckOwnFormAsync() is { } denied)
        {
            return denied;
        }
        var studentId = CurrentStudentId()!.Value;
        var scholarshipCount = await db.StudentScholarships.CountAsync(s => s.StudentId == studentId, cancellationToken);
        var errors = InfoFormRules.ValidateSubmit(request, scholarshipCount, clock.Today);
        if (errors.Count > 0)
        {
            return ServiceResult<InfoFormResponse>.Invalid("Formda düzeltilmesi gereken alanlar var.", errors);
        }

        var now = clock.UtcNow;
        var form = await db.StudentInfoForms.SingleOrDefaultAsync(f => f.StudentId == studentId, cancellationToken);
        if (form is null)
        {
            form = new StudentInfoForm { StudentId = studentId };
            db.StudentInfoForms.Add(form);
        }
        if (form.SubmittedAt is null)
        {
            form.SubmittedAt = now;
        }
        else
        {
            form.UpdatedAt = now;
        }
        InfoFormRules.Apply(form, request.Fields);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<InfoFormResponse>.Ok(await ToResponseAsync(studentId, form, canEdit: true, cancellationToken));
    }

    private async Task<ServiceResult<InfoFormResponse>?> CheckOwnFormAsync()
    {
        if (CurrentStudentId() is not { } studentId)
        {
            return Fail<InfoFormResponse>(ServiceError.Forbidden, "Bilgi formunu yalnızca öğrenci doldurabilir.");
        }
        if (await accessPolicy.CheckDetailAccessAsync(studentId) != StudentAccessResult.Allowed)
        {
            return Fail<InfoFormResponse>(ServiceError.Forbidden, "Bu forma erişim yetkiniz yok.");
        }
        return null;
    }

    public async Task<ServiceResult<InfoFormResponse>> GetForStudentAsync(int studentId, CancellationToken cancellationToken = default)
    {
        // Öğrenci kendi formunu /me ucundan alır; burada yalnızca danışman ve bölüm yetkilisi (salt okunur)
        if (!currentUser.IsInRole(Roles.Advisor) && !currentUser.IsInRole(Roles.DepartmentAdmin))
        {
            return Fail<InfoFormResponse>(ServiceError.Forbidden, "Bilgi formunu yalnızca öğrencinin danışmanı ve bölüm yetkilisi görebilir.");
        }
        switch (await accessPolicy.CheckDetailAccessAsync(studentId, cancellationToken))
        {
            case StudentAccessResult.NotFound:
                return Fail<InfoFormResponse>(ServiceError.NotFound, "Öğrenci bulunamadı.");
            case StudentAccessResult.Forbidden:
                return Fail<InfoFormResponse>(ServiceError.Forbidden, "Bu öğrencinin bilgilerini görme yetkiniz yok.");
        }

        var form = await db.StudentInfoForms.AsNoTracking().SingleOrDefaultAsync(f => f.StudentId == studentId, cancellationToken);
        await audit.LogAsync(AuditActions.StudentViewed, currentUser.UserId, nameof(Student), studentId.ToString(),
            details: "Bilgi formu", cancellationToken: cancellationToken);

        return ServiceResult<InfoFormResponse>.Ok(await ToResponseAsync(studentId, form, canEdit: false, cancellationToken));
    }

    public async Task<ServiceResult<ScholarshipItem>> AddScholarshipAsync(ScholarshipRequest request, CancellationToken cancellationToken = default)
    {
        if (CurrentStudentId() is not { } studentId)
        {
            return Fail<ScholarshipItem>(ServiceError.Forbidden, "Burs bilgisini yalnızca öğrenci ekleyebilir.");
        }
        if (await accessPolicy.CheckDetailAccessAsync(studentId, cancellationToken) != StudentAccessResult.Allowed)
        {
            return Fail<ScholarshipItem>(ServiceError.Forbidden, "Bu işlem için yetkiniz yok.");
        }
        var errors = ScholarshipRules.Validate(request);
        if (errors.Count > 0)
        {
            return ServiceResult<ScholarshipItem>.Invalid("Burs bilgisinde düzeltilmesi gereken alanlar var.", errors);
        }

        var existing = await db.StudentScholarships.Where(s => s.StudentId == studentId).Select(s => s.Type).ToListAsync(cancellationToken);
        if (existing.Count >= ScholarshipRules.MaxRows)
        {
            return Fail<ScholarshipItem>(ServiceError.Validation, $"En fazla {ScholarshipRules.MaxRows} burs satırı eklenebilir.");
        }
        if (ScholarshipRules.IsKyk(request.Type!.Value) && existing.Any(ScholarshipRules.IsKyk))
        {
            return ServiceResult<ScholarshipItem>.Invalid(ScholarshipRules.KykConflictMessage,
                new Dictionary<string, string> { ["type"] = ScholarshipRules.KykConflictMessage });
        }

        var scholarship = ScholarshipRules.Create(studentId, request, clock.UtcNow);
        db.StudentScholarships.Add(scholarship);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (ScholarshipRules.IsKyk(scholarship.Type))
        {
            // Aynı anda iki istekle iki KYK satırı eklenmeye çalışıldı; veritabanındaki tekil indeks ikincisini reddetti
            return Fail<ScholarshipItem>(ServiceError.Conflict, ScholarshipRules.KykConflictMessage);
        }
        return ServiceResult<ScholarshipItem>.Ok(ScholarshipRules.ToItem(scholarship));
    }

    public async Task<ServiceResult<bool>> DeleteScholarshipAsync(int id, CancellationToken cancellationToken = default)
    {
        if (CurrentStudentId() is not { } studentId)
        {
            return Fail<bool>(ServiceError.Forbidden, "Burs bilgisini yalnızca öğrenci silebilir.");
        }
        // Başka öğrencinin satırı "yok" gibi görünür (varlığı sızdırılmaz)
        var scholarship = await db.StudentScholarships.SingleOrDefaultAsync(s => s.Id == id && s.StudentId == studentId, cancellationToken);
        if (scholarship is null)
        {
            return Fail<bool>(ServiceError.NotFound, "Burs satırı bulunamadı.");
        }
        db.StudentScholarships.Remove(scholarship);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<bool>.Ok(true);
    }

    /// <summary>Öğrencinin kendi formunun PDF'i (fakülte formu düzeninde).</summary>
    public async Task<ServiceResult<InfoFormPdfData>> GetPdfDataMineAsync(CancellationToken cancellationToken = default)
    {
        if (CurrentStudentId() is not { } studentId)
        {
            return Fail<InfoFormPdfData>(ServiceError.Forbidden, "Bu formun çıktısını alma yetkiniz yok.");
        }
        return await BuildPdfDataAsync(studentId, cancellationToken);
    }

    /// <summary>
    /// Aktif danışman ve bölüm yetkilisi için PDF. Erişim, formu görüntülemeyle aynı kuraldan geçer;
    /// her indirme "Bilgi formu PDF" olarak kayda geçer (formun değerleri yazılmaz).
    /// </summary>
    public async Task<ServiceResult<InfoFormPdfData>> GetPdfDataForStudentAsync(int studentId, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsInRole(Roles.Advisor) && !currentUser.IsInRole(Roles.DepartmentAdmin))
        {
            return Fail<InfoFormPdfData>(ServiceError.Forbidden, "Bilgi formunu yalnızca öğrencinin danışmanı ve bölüm yetkilisi görebilir.");
        }
        switch (await accessPolicy.CheckDetailAccessAsync(studentId, cancellationToken))
        {
            case StudentAccessResult.NotFound:
                return Fail<InfoFormPdfData>(ServiceError.NotFound, "Öğrenci bulunamadı.");
            case StudentAccessResult.Forbidden:
                return Fail<InfoFormPdfData>(ServiceError.Forbidden, "Bu öğrencinin bilgilerini görme yetkiniz yok.");
        }
        var result = await BuildPdfDataAsync(studentId, cancellationToken);
        if (result.Succeeded)
        {
            await audit.LogAsync(AuditActions.InfoFormPdfExported, currentUser.UserId, nameof(Student), studentId.ToString(),
                details: "Bilgi formu PDF", cancellationToken: cancellationToken);
        }
        return result;
    }

    private async Task<ServiceResult<InfoFormPdfData>> BuildPdfDataAsync(int studentId, CancellationToken cancellationToken)
    {
        var form = await db.StudentInfoForms.AsNoTracking().SingleOrDefaultAsync(f => f.StudentId == studentId, cancellationToken);
        if (form?.SubmittedAt is null)
        {
            // Taslak, fakültenin resmi formu gibi görünmemeli (8.2): PDF yalnızca gönderilmiş formdan üretilir
            return Fail<InfoFormPdfData>(ServiceError.NotFound, "Öğrenci bilgi formunu henüz göndermemiş.");
        }
        var student = await db.Students.AsNoTracking()
            .Where(s => s.Id == studentId)
            .Select(s => new { s.FirstName, s.LastName, s.StudentNumber, s.EducationType, s.Gpa, s.Department.Name, s.Department.FacultyName })
            .SingleAsync(cancellationToken);
        var scholarships = await db.StudentScholarships.AsNoTracking()
            .Where(s => s.StudentId == studentId)
            .Select(s => new { s.MonthlyAmount, s.IsRepayable })
            .ToListAsync(cancellationToken);
        var grants = scholarships.Where(s => !s.IsRepayable).ToList();
        var loans = scholarships.Where(s => s.IsRepayable).ToList();

        byte[]? photo = null;
        var storedPhoto = await db.StudentPhotos.AsNoTracking()
            .Where(p => p.StudentId == studentId).Select(p => p.StoredName).SingleOrDefaultAsync(cancellationToken);
        if (storedPhoto is not null && storage.OpenRead(storedPhoto) is { } stream)
        {
            await using (stream)
            {
                using var buffer = new MemoryStream();
                await stream.CopyToAsync(buffer, cancellationToken);
                photo = buffer.ToArray();
            }
        }

        var formDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(form.UpdatedAt ?? form.SubmittedAt.Value, clock.TimeZone));
        return ServiceResult<InfoFormPdfData>.Ok(new InfoFormPdfData(
            student.FacultyName,
            $"{student.FirstName} {student.LastName}",
            student.StudentNumber,
            student.Name,
            student.EducationType,
            student.Gpa,
            InfoFormRules.ToFields(form),
            Provinces.NameOf(form.BirthProvinceCode),
            Countries.DescribeLocation(form.FamilyCountryCode, form.FamilyProvinceCode, form.FamilyCity),
            formDate,
            grants.Count > 0 ? grants.Sum(s => s.MonthlyAmount) : null,
            loans.Count > 0 ? loans.Sum(s => s.MonthlyAmount) : null,
            photo));
    }

    private int? CurrentStudentId() =>
        currentUser.IsInRole(Roles.Student) ? currentUser.StudentId : null;

    private async Task<InfoFormResponse> ToResponseAsync(int studentId, StudentInfoForm? form, bool canEdit, CancellationToken cancellationToken)
    {
        var scholarships = (await db.StudentScholarships.AsNoTracking()
                .Where(s => s.StudentId == studentId)
                .OrderBy(s => s.Type).ThenBy(s => s.Id)
                .ToListAsync(cancellationToken))
            .Select(ScholarshipRules.ToItem)
            .ToList();
        var photoUploadedAt = await db.StudentPhotos.AsNoTracking()
            .Where(p => p.StudentId == studentId)
            .Select(p => (DateTime?)p.UploadedAt)
            .SingleOrDefaultAsync(cancellationToken);
        var completion = InfoFormCompletion.Compute(form, scholarships.Count);
        return form is null
            ? new InfoFormResponse(studentId, null, null, null, null, null, canEdit, scholarships, photoUploadedAt,
                InfoFormStatus.NotStarted, completion)
            : new InfoFormResponse(
                studentId,
                InfoFormRules.ToFields(form),
                Provinces.NameOf(form.BirthProvinceCode),
                Countries.DescribeLocation(form.FamilyCountryCode, form.FamilyProvinceCode, form.FamilyCity),
                form.SubmittedAt,
                form.UpdatedAt,
                canEdit,
                scholarships,
                photoUploadedAt,
                InfoFormCompletion.StatusOf(form),
                completion);
    }

    private static ServiceResult<T> Fail<T>(ServiceError error, string message) => ServiceResult<T>.Fail(error, message);
}
