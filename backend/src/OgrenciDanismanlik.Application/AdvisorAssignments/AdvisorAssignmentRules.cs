using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.AdvisorAssignments;

/// <summary>Bir öğrenci için atama isteğinin sonucu.</summary>
public enum AssignmentDecision
{
    /// <summary>Öğrenci zaten bu danışmanda; yeni kayıt açılmaz.</summary>
    Unchanged,

    /// <summary>Aktif ataması yok; yeni atama açılır.</summary>
    Assign,

    /// <summary>Başka danışmanda; mevcut atama kapatılır, yenisi açılır.</summary>
    Reassign
}

/// <summary>
/// Danışman atama iş kuralları (rapor F11, Senaryo 5, Bölüm 11). Veritabanına ve saate bağımlı değildir;
/// birim testiyle doğrudan sınanır.
/// </summary>
public static class AdvisorAssignmentRules
{
    /// <summary>Tek istekte atanabilecek en fazla öğrenci sayısı.</summary>
    public const int MaxBatchSize = 200;
    public const int NoteMaxLength = 500;

    /// <summary>İsteğin biçimini doğrular; geçerliyse null, değilse Türkçe hata mesajı.</summary>
    public static string? ValidateRequest(AssignAdvisorRequest request)
    {
        if (request.StudentIds is null || request.StudentIds.Count == 0)
        {
            return "En az bir öğrenci seçmelisiniz.";
        }
        if (request.StudentIds.Count > MaxBatchSize)
        {
            return $"Tek seferde en fazla {MaxBatchSize} öğrenci atanabilir.";
        }
        if (request.StudentIds.Distinct().Count() != request.StudentIds.Count)
        {
            return "Aynı öğrenci listede birden fazla kez seçilmiş.";
        }
        if ((request.Note?.Trim().Length ?? 0) > NoteMaxLength)
        {
            return $"Atama notu en fazla {NoteMaxLength} karakter olabilir.";
        }
        return null;
    }

    /// <summary>
    /// Öğrenciye danışman atanabilir mi? OBİS'te pasif, mezun, kaydı silinmiş veya yatay geçişle ayrılmış öğrenciye atanamaz.
    /// Kaydını donduran, değişim programında (Erasmus/Farabi/Mevlana) olan veya uzaklaştırma cezası alan öğrenci
    /// hâlâ bölümün öğrencisidir ve döndüğünde danışmana ihtiyaç duyar; bu yüzden atanabilir.
    /// </summary>
    public static bool IsStudentAssignable(bool isActive, StudentStatus status) =>
        isActive && IsEnrolledStatus(status);

    /// <summary>Öğrencinin bölümle kaydı sürüyor mu (danışman atanabilecek durumlar)?</summary>
    public static bool IsEnrolledStatus(StudentStatus status) =>
        status is StudentStatus.Active or StudentStatus.Frozen or StudentStatus.Erasmus or StudentStatus.Farabi
            or StudentStatus.Mevlana or StudentStatus.DisciplinarySuspension;

    /// <summary>Öğrencinin mevcut aktif danışmanına göre ne yapılacağı (tek aktif atama kuralı).</summary>
    public static AssignmentDecision Decide(int? currentAdvisorId, int targetAdvisorId) => currentAdvisorId switch
    {
        null => AssignmentDecision.Assign,
        var id when id == targetAdvisorId => AssignmentDecision.Unchanged,
        _ => AssignmentDecision.Reassign
    };

    /// <summary>
    /// Değişiklik tarihi: eski atamanın bitişi ve yeni atamanın başlangıcı. Normalde bugündür; mevcut atama
    /// ileri bir tarihte başlıyorsa (OBİS'ten öyle geldiyse) o tarih kullanılır, böylece bitiş başlangıçtan önce olmaz.
    /// </summary>
    public static DateOnly ChangeDate(DateOnly? currentStartDate, DateOnly today) =>
        currentStartDate is { } start && start > today ? start : today;

    /// <summary>Boş veya yalnızca boşluk olan notu null'a çevirir.</summary>
    public static string? NormalizeNote(string? note) =>
        string.IsNullOrWhiteSpace(note) ? null : note.Trim();
}
