using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.InfoForms;

/// <summary>
/// Fakültenin basılı öğrenci bilgi formu (TF-ÖİŞL-13). PDF bu formun düzeninde üretilir (6.1).
/// Form revize edilirse yalnızca bu sabitler ve PDF düzeni güncellenir.
/// </summary>
public static class FacultyInfoForm
{
    public const string DocumentNo = "TF-ÖİŞL-13";
    public const string RevisionDate = "03.08.2026";
    public const string University = "T.C. SELÇUK ÜNİVERSİTESİ";
    public const string Title = "ÖĞRENCİ BİLGİ FORMU";
    public const string Declaration = "Yukarıda yer alan bilgilerin tarafımdan doğru ve eksiksiz olarak doldurulduğunu beyan ederim.";
}

/// <summary>
/// PDF'e basılacak her şey: OBİS'ten gelen satırlar, formun alanları ve burs satırlarından türetilen son üç satır.
/// Burs değerlendirme bölümü fakülte formunda olmadığı için PDF'e girmez.
/// </summary>
public sealed record InfoFormPdfData(
    string FacultyName,
    string FullName,
    string StudentNumber,
    string DepartmentName,
    EducationType EducationType,
    decimal? Gpa,
    InfoFormFields Fields,
    string? BirthProvinceName,
    /// <summary>Ailenin yaşadığı yerin adı: Türkiye'de il ("Konya"), yurt dışında "Berlin, Almanya".</summary>
    string? FamilyProvinceName,
    /// <summary>Formun tarihi: son kayıt (güncelleme yoksa ilk gönderim), yerel saatle.</summary>
    DateOnly FormDate,
    /// <summary>Karşılıksız burs/bursların aylık toplamı; burs yoksa null ("HAYIR").</summary>
    decimal? GrantMonthlyTotal,
    /// <summary>Geri ödemeli öğrenim kredilerinin aylık toplamı; yoksa null.</summary>
    decimal? LoanMonthlyTotal,
    byte[]? Photo);

/// <summary>PDF dosyasını üretir (uygulaması Infrastructure'da, QuestPDF).</summary>
public interface IInfoFormPdfWriter
{
    byte[] Write(InfoFormPdfData data);
}
