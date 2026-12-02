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
    Task<ServiceResult<InfoFormResponse>> SaveMineAsync(InfoFormRequest request, CancellationToken cancellationToken = default);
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

    public async Task<ServiceResult<InfoFormResponse>> SaveMineAsync(InfoFormRequest request, CancellationToken cancellationToken = default)
    {
        if (CurrentStudentId() is not { } studentId)
        {
            return Fail<InfoFormResponse>(ServiceError.Forbidden, "Bilgi formunu yalnızca öğrenci doldurabilir.");
        }
        if (await accessPolicy.CheckDetailAccessAsync(studentId, cancellationToken) != StudentAccessResult.Allowed)
        {
            return Fail<InfoFormResponse>(ServiceError.Forbidden, "Bu forma erişim yetkiniz yok.");
        }
        var errors = InfoFormRules.Validate(request, clock.Today);

        // "Burs alıyor musunuz?" cevabı satırlarla tutarlı olmalı (satırlar ayrı uçlardan, önceden eklenir)
        var scholarshipCount = await db.StudentScholarships.CountAsync(s => s.StudentId == studentId, cancellationToken);
        if (request.Fields.ReceivesScholarship == true && scholarshipCount == 0)
        {
            errors["receivesScholarship"] = "Aldığınız burs ve kredileri aşağıdaki listeye ekleyin.";
        }
        else if (request.Fields.ReceivesScholarship == false && scholarshipCount > 0)
        {
            errors["receivesScholarship"] = "Listede burs satırları var; \"Evet\"i seçin ya da satırları silin.";
        }
        if (errors.Count > 0)
        {
            return ServiceResult<InfoFormResponse>.Invalid("Formda düzeltilmesi gereken alanlar var.", errors);
        }

        var form = await db.StudentInfoForms.SingleOrDefaultAsync(f => f.StudentId == studentId, cancellationToken);
        if (form is null)
        {
            form = new StudentInfoForm { StudentId = studentId, SubmittedAt = clock.UtcNow };
            db.StudentInfoForms.Add(form);
        }
        else
        {
            form.UpdatedAt = clock.UtcNow;
        }
        InfoFormRules.Apply(form, request.Fields);
        await db.SaveChangesAsync(cancellationToken);

        return ServiceResult<InfoFormResponse>.Ok(await ToResponseAsync(studentId, form, canEdit: true, cancellationToken));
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
        if (form is null)
        {
            return Fail<InfoFormPdfData>(ServiceError.NotFound, "Öğrenci bilgi formunu henüz doldurmamış.");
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

        var formDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(form.UpdatedAt ?? form.SubmittedAt, clock.TimeZone));
        return ServiceResult<InfoFormPdfData>.Ok(new InfoFormPdfData(
            student.FacultyName,
            $"{student.FirstName} {student.LastName}",
            student.StudentNumber,
            student.Name,
            student.EducationType,
            student.Gpa,
            InfoFormRules.ToFields(form),
            Provinces.NameOf(form.BirthProvinceCode),
            Provinces.NameOf(form.FamilyProvinceCode),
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
        return form is null
            ? new InfoFormResponse(studentId, null, null, null, null, null, canEdit, scholarships, photoUploadedAt)
            : new InfoFormResponse(
                studentId,
                InfoFormRules.ToFields(form),
                Provinces.NameOf(form.BirthProvinceCode),
                Provinces.NameOf(form.FamilyProvinceCode),
                form.SubmittedAt,
                form.UpdatedAt,
                canEdit,
                scholarships,
                photoUploadedAt);
    }

    private static ServiceResult<T> Fail<T>(ServiceError error, string message) => ServiceResult<T>.Fail(error, message);
}
