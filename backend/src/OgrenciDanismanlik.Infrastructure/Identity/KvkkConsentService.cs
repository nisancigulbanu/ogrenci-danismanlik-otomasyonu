using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Auth;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Documents;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.Infrastructure.Identity;

/// <summary>
/// "KVKK ve gizlilik" sayfasının işlemleri (9.3). Hesap ve oturumlara (Identity, refresh token) dokunduğu için
/// AuthService gibi Infrastructure'dadır. Herkes yalnızca kendi kaydını görür; geri alma yalnızca öğrencide vardır
/// (personelin taahhüdü görevin şartıdır, rıza değildir).
/// </summary>
public sealed class KvkkConsentService(
    AppDbContext db,
    UserManager<AppUser> userManager,
    ICurrentUser currentUser,
    IKvkkNoticeProvider noticeProvider,
    IKvkkConsentPdfWriter pdfWriter,
    IDocumentStorage storage,
    IAuditLogger audit,
    IAppClock clock) : IKvkkConsentService
{
    private static readonly ConsentKind[] WithdrawableKinds =
        [ConsentKind.AdvisorAccess, ConsentKind.SpecialCategoryData, ConsentKind.Scholarship];

    public async Task<ServiceResult<MyConsent>> GetMineAsync(CancellationToken cancellationToken = default)
    {
        if (await CurrentAppUserAsync() is not { } user)
        {
            return ServiceResult<MyConsent>.Fail(ServiceError.NotFound, "Kullanıcı bulunamadı.");
        }
        var history = await HistoryAsync(user.Id, cancellationToken);
        return ServiceResult<MyConsent>.Ok(new MyConsent(
            noticeProvider.GetNotice().Version, IsStudent, user.KvkkConsentAt, user.KvkkConsentVersion, history));
    }

    public async Task<ServiceResult<ConsentPdfFile>> DownloadMineAsync(CancellationToken cancellationToken = default)
    {
        if (await CurrentAppUserAsync() is not { } user)
        {
            return ServiceResult<ConsentPdfFile>.Fail(ServiceError.NotFound, "Kullanıcı bulunamadı.");
        }
        var history = await HistoryAsync(user.Id, cancellationToken);
        if (history.Count == 0)
        {
            return ServiceResult<ConsentPdfFile>.Fail(ServiceError.NotFound, "Henüz kayıtlı bir onayınız yok.");
        }

        // Her maddenin son kaydı (geçmiş en yeniden eskiye sıralı)
        var current = history.GroupBy(h => h.Kind).Select(g => g.First())
            .OrderBy(h => h.Kind).Select(h => h with { OccurredAt = ToLocal(h.OccurredAt) }).ToList();
        var studentNumber = user.StudentId is { } sid
            ? await db.Students.Where(s => s.Id == sid).Select(s => s.StudentNumber).FirstOrDefaultAsync(cancellationToken)
            : null;
        var withdrawn = IsStudent && current.Any(h => h.Kind != ConsentKind.NoticeRead && !h.Granted);
        var data = new ConsentPdfData(user.DisplayName, user.UserName ?? "", studentNumber,
            IsStudent ? "Öğrenci" : "Personel", current.Max(h => h.Version)!, current, withdrawn, clock.LocalNow);

        var name = IsStudent ? $"kvkk-onam-formu-{studentNumber}.pdf" : "kvkk-gizlilik-taahhudu.pdf";
        return ServiceResult<ConsentPdfFile>.Ok(new ConsentPdfFile(pdfWriter.Write(data), name));
    }

    public async Task<ServiceResult<bool>> WithdrawMineAsync(WithdrawConsentRequest request, CancellationToken cancellationToken = default)
    {
        if (!IsStudent || currentUser.StudentId is not { } studentId)
        {
            return ServiceResult<bool>.Fail(ServiceError.Forbidden,
                "Rızanın geri alınması yalnızca öğrenci hesaplarında vardır; gizlilik taahhüdü görevin şartıdır.");
        }
        if (!request.Confirm)
        {
            return ServiceResult<bool>.Invalid("Geri almayı onaylamanız gerekiyor.",
                new Dictionary<string, string> { ["confirm"] = "Bilgilerinizin silineceğini onaylayın." });
        }
        if (await CurrentAppUserAsync() is not { } user)
        {
            return ServiceResult<bool>.Fail(ServiceError.NotFound, "Kullanıcı bulunamadı.");
        }

        // Rızaya dayanan veriler: bilgi formu, burs satırları, fotoğraf. İzlenen silme olduğundan işlem kaydına
        // "silindi" olarak düşer (değerler maskeli). OBİS verisi ve danışmanlık kayıtları kanuni yükümlülüğe dayanır, kalır.
        var form = await db.StudentInfoForms.FirstOrDefaultAsync(f => f.StudentId == studentId, cancellationToken);
        var scholarships = await db.StudentScholarships.Where(s => s.StudentId == studentId).ToListAsync(cancellationToken);
        var photo = await db.StudentPhotos.FirstOrDefaultAsync(p => p.StudentId == studentId, cancellationToken);
        if (form is not null) db.StudentInfoForms.Remove(form);
        db.StudentScholarships.RemoveRange(scholarships);
        if (photo is not null) db.StudentPhotos.Remove(photo);

        var now = clock.UtcNow;
        var version = noticeProvider.GetNotice().Version;
        foreach (var kind in WithdrawableKinds)
        {
            db.ConsentRecords.Add(new ConsentRecord
            {
                UserId = user.Id, StudentId = studentId, Kind = kind, Version = version, Granted = false, OccurredAt = now
            });
        }
        await db.SaveChangesAsync(cancellationToken);
        if (photo is not null)
        {
            storage.Delete(photo.StoredName);
        }

        // Yeniden girişte onay ekranı açılır; açık oturumlar kapanır
        user.KvkkConsentVersion = null;
        user.KvkkConsentAt = null;
        await userManager.UpdateAsync(user);
        await db.RefreshTokens.Where(t => t.UserId == user.Id && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);

        var removed = new List<string>();
        if (form is not null) removed.Add("bilgi formu");
        if (scholarships.Count > 0) removed.Add($"{scholarships.Count} burs satırı");
        if (photo is not null) removed.Add("fotoğraf");
        await audit.LogAsync(AuditActions.KvkkConsentWithdrawn, user.Id, "Student", studentId.ToString(),
            $"Sürüm {version}; silinen: {(removed.Count == 0 ? "yok" : string.Join(", ", removed))}", cancellationToken);
        return ServiceResult<bool>.Ok(true);
    }

    private bool IsStudent => currentUser.Roles.Contains(Roles.Student);

    private async Task<AppUser?> CurrentAppUserAsync() =>
        currentUser.UserId is { } id ? await userManager.FindByIdAsync(id) : null;

    private async Task<IReadOnlyList<ConsentHistoryItem>> HistoryAsync(string userId, CancellationToken ct)
    {
        var rows = await db.ConsentRecords.AsNoTracking().Where(c => c.UserId == userId)
            .OrderByDescending(c => c.OccurredAt).ThenByDescending(c => c.Id)
            .Select(c => new { c.Kind, c.Version, c.Granted, c.OccurredAt }).ToListAsync(ct);
        return rows.Select(r => new ConsentHistoryItem(r.Kind, KvkkConsentRules.LabelOf(r.Kind), r.Version, r.Granted,
            DateTime.SpecifyKind(r.OccurredAt, DateTimeKind.Utc))).ToList();
    }

    private DateTime ToLocal(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), clock.TimeZone);
}
