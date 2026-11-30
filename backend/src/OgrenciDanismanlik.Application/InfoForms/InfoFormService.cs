using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Application.InfoForms;

public interface IInfoFormService
{
    Task<ServiceResult<InfoFormResponse>> GetMineAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<InfoFormResponse>> SaveMineAsync(InfoFormRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<InfoFormResponse>> GetForStudentAsync(int studentId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Öğrenci bilgi formu (5.4). Yetki kuralları:
/// - Formu yalnızca öğrencinin kendisi doldurur ve günceller.
/// - Öğrencinin aktif danışmanı ve bölüm yetkilisi (kendi bölümü) salt okunur görür; erişim IStudentAccessPolicy'den geçer,
///   ret audit'e yazılır. Her görüntüleme "StudentViewed / Bilgi formu" olarak kayda geçer.
/// - Sistem yöneticisi formu göremez.
/// KVKK onayı (bilgi formu maddesi dahil) hesap kapısında zorunludur: onaylamayan kullanıcı bu uçlara ulaşamaz.
/// </summary>
public class InfoFormService(
    IApplicationDbContext db,
    IStudentAccessPolicy accessPolicy,
    ICurrentUser currentUser,
    IAuditLogger audit,
    IAppClock clock) : IInfoFormService
{
    public async Task<ServiceResult<InfoFormResponse>> GetMineAsync(CancellationToken cancellationToken = default)
    {
        if (CurrentStudentId() is not { } studentId)
        {
            return Fail(ServiceError.Forbidden, "Bilgi formunu yalnızca öğrenci doldurabilir.");
        }
        var form = await db.StudentInfoForms.AsNoTracking().SingleOrDefaultAsync(f => f.StudentId == studentId, cancellationToken);
        return ServiceResult<InfoFormResponse>.Ok(ToResponse(studentId, form, canEdit: true));
    }

    public async Task<ServiceResult<InfoFormResponse>> SaveMineAsync(InfoFormRequest request, CancellationToken cancellationToken = default)
    {
        if (CurrentStudentId() is not { } studentId)
        {
            return Fail(ServiceError.Forbidden, "Bilgi formunu yalnızca öğrenci doldurabilir.");
        }
        if (await accessPolicy.CheckDetailAccessAsync(studentId, cancellationToken) != StudentAccessResult.Allowed)
        {
            return Fail(ServiceError.Forbidden, "Bu forma erişim yetkiniz yok.");
        }
        var errors = InfoFormRules.Validate(request, clock.Today);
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

        return ServiceResult<InfoFormResponse>.Ok(ToResponse(studentId, form, canEdit: true));
    }

    public async Task<ServiceResult<InfoFormResponse>> GetForStudentAsync(int studentId, CancellationToken cancellationToken = default)
    {
        // Öğrenci kendi formunu /me ucundan alır; burada yalnızca danışman ve bölüm yetkilisi (salt okunur)
        if (!currentUser.IsInRole(Roles.Advisor) && !currentUser.IsInRole(Roles.DepartmentAdmin))
        {
            return Fail(ServiceError.Forbidden, "Bilgi formunu yalnızca öğrencinin danışmanı ve bölüm yetkilisi görebilir.");
        }
        switch (await accessPolicy.CheckDetailAccessAsync(studentId, cancellationToken))
        {
            case StudentAccessResult.NotFound:
                return Fail(ServiceError.NotFound, "Öğrenci bulunamadı.");
            case StudentAccessResult.Forbidden:
                return Fail(ServiceError.Forbidden, "Bu öğrencinin bilgilerini görme yetkiniz yok.");
        }

        var form = await db.StudentInfoForms.AsNoTracking().SingleOrDefaultAsync(f => f.StudentId == studentId, cancellationToken);
        await audit.LogAsync(AuditActions.StudentViewed, currentUser.UserId, nameof(Student), studentId.ToString(),
            details: "Bilgi formu", cancellationToken: cancellationToken);

        return ServiceResult<InfoFormResponse>.Ok(ToResponse(studentId, form, canEdit: false));
    }

    private int? CurrentStudentId() =>
        currentUser.IsInRole(Roles.Student) ? currentUser.StudentId : null;

    private static InfoFormResponse ToResponse(int studentId, StudentInfoForm? form, bool canEdit) =>
        form is null
            ? new InfoFormResponse(studentId, null, null, null, null, null, canEdit)
            : new InfoFormResponse(
                studentId,
                InfoFormRules.ToFields(form),
                Provinces.NameOf(form.BirthProvinceCode),
                Provinces.NameOf(form.FamilyProvinceCode),
                form.SubmittedAt,
                form.UpdatedAt,
                canEdit);

    private static ServiceResult<InfoFormResponse> Fail(ServiceError error, string message) =>
        ServiceResult<InfoFormResponse>.Fail(error, message);
}
