using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Auth;

// KVKK (9.3): aydınlatma metni, öğrenci açık rıza (onam) metni, personel gizlilik taahhüdü ve çerez bilgilendirmesi
// ayrı metinlerdir. Onay madde madde alınır ve ConsentRecords tablosuna tarihiyle yazılır.

/// <summary>Başlığı ve markdown içeriğiyle bir metin.</summary>
public sealed record KvkkDocument(string Title, string Content);

/// <summary>Onay maddesi: istemcinin gönderdiği anahtar (ör. "advisor-access") ve onay kutusunun metni.</summary>
public sealed record KvkkConsentItem(string Key, ConsentKind Kind, string Label);

/// <summary>Hesap kurulumunda ve "KVKK ve gizlilik" sayfasında gösterilen metinler ve role göre maddeler.</summary>
public sealed record KvkkDocuments(
    string Version, KvkkDocument Notice, KvkkDocument ExplicitConsent, KvkkDocument StaffConfidentiality, KvkkDocument Cookies,
    IReadOnlyList<KvkkConsentItem> StudentItems, IReadOnlyList<KvkkConsentItem> StaffItems);

/// <summary>Onay isteği: işaretlenen maddelerin anahtarları. Rolün tüm maddeleri işaretli olmalıdır.</summary>
public sealed record KvkkConsentRequest(IReadOnlyList<string>? AcceptedItems);

/// <summary>Öğrencinin rıza durumu (danışman ve bölüm başkanı ekranındaki rozet).</summary>
public enum ConsentStatus
{
    /// <summary>Güncel sürümün tüm öğrenci maddeleri onaylı.</summary>
    Given,

    /// <summary>Henüz onay yok ya da eski sürüm onaylı (öğrenci bir sonraki girişte onaylayacak).</summary>
    Pending,

    /// <summary>Öğrenci rızasını geri aldı (bilgi formu, burs bilgileri ve fotoğraf silindi).</summary>
    Withdrawn
}

/// <summary>Bir maddenin geçmişteki tek kaydı.</summary>
public sealed record ConsentHistoryItem(ConsentKind Kind, string Label, string Version, bool Granted, DateTime OccurredAt);

/// <summary>Kullanıcının kendi rıza durumu ("KVKK ve gizlilik" sayfası).</summary>
public sealed record MyConsent(
    string CurrentVersion, bool IsStudent, DateTime? ConsentedAt, string? ConsentedVersion,
    IReadOnlyList<ConsentHistoryItem> History);

/// <summary>Rızanın geri alınması: yanlışlıkla tıklanmasın diye öğrencinin açıkça onaylaması gerekir.</summary>
public sealed record WithdrawConsentRequest(bool Confirm);

/// <summary>Madde kataloğu ve kurallar (saf, birim testli).</summary>
public static class KvkkConsentRules
{
    public static readonly KvkkConsentItem NoticeRead = new("notice", ConsentKind.NoticeRead,
        "Aydınlatma metnini ve çerez bilgilendirmesini okudum, anladım.");

    public static readonly IReadOnlyList<KvkkConsentItem> StudentItems =
    [
        NoticeRead,
        new("advisor-access", ConsentKind.AdvisorAccess,
            "Kimlik, iletişim, akademik ve danışmanlık bilgilerimin, bilgi formum ve fotoğrafım dahil, aktif danışmanım ve bölüm başkanı tarafından görülmesine ve akademik danışmanlık amacıyla kullanılmasına açık rıza veriyorum."),
        new("special-data", ConsentKind.SpecialCategoryData,
            "Bilgi formundaki sağlık ve özel durum bilgilerimin (özel nitelikli kişisel veri) yalnızca danışmanlık ve burs değerlendirmesi amacıyla işlenmesine açık rıza veriyorum."),
        new("scholarship", ConsentKind.Scholarship,
            "Aile, gelir ve barınma bilgilerimin burs ve yemek bursu değerlendirmesinde kullanılmasına açık rıza veriyorum.")
    ];

    public static readonly IReadOnlyList<KvkkConsentItem> StaffItems =
    [
        NoticeRead,
        new("confidentiality", ConsentKind.StaffConfidentiality,
            "Gizlilik taahhütnamesini okudum; öğrenci verilerini yalnızca görevim için kullanacağımı ve paylaşmayacağımı taahhüt ederim.")
    ];

    /// <summary>Öğrenci rolü öğrenci maddelerini, diğer roller (danışman, bölüm başkanı, sistem yöneticisi) personel maddelerini onaylar.</summary>
    public static IReadOnlyList<KvkkConsentItem> ItemsFor(bool isStudent) => isStudent ? StudentItems : StaffItems;

    /// <summary>Eksik maddelerin metinleri (hepsi işaretliyse boş). Bilinmeyen anahtarlar yok sayılır.</summary>
    public static IReadOnlyList<string> Missing(bool isStudent, IEnumerable<string>? accepted)
    {
        var set = (accepted ?? []).Select(a => a.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return ItemsFor(isStudent).Where(i => !set.Contains(i.Key)).Select(i => i.Label).ToList();
    }

    public static string LabelOf(ConsentKind kind) =>
        StudentItems.Concat(StaffItems).First(i => i.Kind == kind).Label;

    /// <summary>
    /// Öğrencinin durumu, rıza maddelerinin her birinin son kaydından: herhangi biri geri alınmışsa Withdrawn; hepsi
    /// güncel sürümde verilmişse Given; aksi halde Pending.
    /// </summary>
    public static ConsentStatus StatusOf(IEnumerable<(ConsentKind Kind, string Version, bool Granted, DateTime OccurredAt)> records, string currentVersion)
    {
        var latest = records.GroupBy(r => r.Kind).ToDictionary(g => g.Key, g => g.MaxBy(r => r.OccurredAt));
        var kinds = StudentItems.Where(i => i.Kind != ConsentKind.NoticeRead).Select(i => i.Kind).ToList();
        if (kinds.Any(k => latest.TryGetValue(k, out var r) && !r.Granted))
        {
            return ConsentStatus.Withdrawn;
        }
        return kinds.All(k => latest.TryGetValue(k, out var r) && r.Granted && r.Version == currentVersion)
            ? ConsentStatus.Given
            : ConsentStatus.Pending;
    }

    /// <summary>Öğrencinin rıza durumunu veritabanından okur (danışman ve bölüm başkanı ekranları).</summary>
    public static async Task<ConsentStatus> StatusForStudentAsync(
        IApplicationDbContext db, int studentId, string currentVersion, CancellationToken cancellationToken)
    {
        var rows = await db.ConsentRecords.AsNoTracking().Where(c => c.StudentId == studentId)
            .Select(c => new { c.Kind, c.Version, c.Granted, c.OccurredAt }).ToListAsync(cancellationToken);
        return StatusOf(rows.Select(r => (r.Kind, r.Version, r.Granted, r.OccurredAt)), currentVersion);
    }
}

/// <summary>Kullanıcının kendi KVKK işlemleri: durum, onam formu PDF'i, rızanın geri alınması.</summary>
public interface IKvkkConsentService
{
    Task<ServiceResult<MyConsent>> GetMineAsync(CancellationToken cancellationToken = default);

    /// <summary>Onam formu (PDF): onaylanan maddeler, sürüm ve tarih.</summary>
    Task<ServiceResult<ConsentPdfFile>> DownloadMineAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Öğrenci açık rızasını geri alır: bilgi formu, burs satırları ve fotoğraf (diskteki dosya dahil) silinir, geri alma
    /// kaydı yazılır, hesap yeniden onay bekler ve tüm oturumlar kapanır.
    /// </summary>
    Task<ServiceResult<bool>> WithdrawMineAsync(WithdrawConsentRequest request, CancellationToken cancellationToken = default);
}

/// <summary>Onam formu PDF'i.</summary>
public sealed record ConsentPdfFile(byte[] Content, string FileName);

/// <summary>Onam formu PDF'ine girecek bilgiler (Infrastructure'da QuestPDF ile yazılır).</summary>
public sealed record ConsentPdfData(
    string DisplayName, string UserName, string? StudentNumber, string RoleLabel, string Version,
    IReadOnlyList<ConsentHistoryItem> CurrentItems, bool Withdrawn, DateTime GeneratedAtLocal);

public interface IKvkkConsentPdfWriter
{
    byte[] Write(ConsentPdfData data);
}
