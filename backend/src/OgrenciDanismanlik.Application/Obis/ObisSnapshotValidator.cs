using System.Net.Mail;
using System.Text.RegularExpressions;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Obis;

/// <summary>
/// OBİS'ten gelen verinin yazılmadan önce doğrulanması (rapor 8.6, adım 4): zorunlu alanlar, tekrar eden kayıtlar,
/// biçim/aralık ve kayıtlar arası referanslar. Saf fonksiyon (birim testli).
/// Mesajlar kişi bilgisi içermez (öğrenci numarası, ad yok); kural başına etkilenen kayıt sayısını söyler.
/// Çünkü mesajlar sistem yöneticisinin ekranında görünür ve sistem yöneticisi öğrenci verisi görmez.
/// </summary>
public static partial class ObisSnapshotValidator
{
    public const int MinClassYear = 1;
    public const int MaxClassYear = 7;
    public const decimal MaxGpa = 4.00m;

    /// <summary>
    /// <paramref name="emailDomains"/> verilirse e-posta alan adları da denetlenir: personel <c>ad@{Staff}</c>,
    /// öğrenci <c>ogrencino@{Student}</c>. Verilmezse (testlerdeki küçük veri setleri) yalnızca biçim denetlenir.
    /// </summary>
    public static IReadOnlyList<string> Validate(ObisSnapshot s, ObisEmailDomains? emailDomains = null)
    {
        var errors = new ErrorCounter();

        // Bölümler
        Required(errors, "Bölüm", s.Departments, d => [d.Code, d.Name]);
        Duplicates(errors, "Bölüm", "bölüm kodu", s.Departments, d => d.Code);
        errors.AddIf("Bölüm", "bölüm kodu 6 haneli değil", s.Departments, d => !string.IsNullOrWhiteSpace(d.Code) && !IsDepartmentCode(d.Code));
        var departments = Keys(s.Departments, d => d.Code);

        // Danışmanlar
        Required(errors, "Danışman", s.Advisors, a => [a.StaffCode, a.FirstName, a.LastName, a.DepartmentCode]);
        Duplicates(errors, "Danışman", "sicil numarası", s.Advisors, a => a.StaffCode);
        errors.AddIf("Danışman", "bölüm kodu bilinmiyor", s.Advisors, a => !string.IsNullOrWhiteSpace(a.DepartmentCode) && !departments.Contains(a.DepartmentCode));
        errors.AddIf("Danışman", "e-posta biçimi geçersiz", s.Advisors, a => !IsEmail(a.Email));
        if (emailDomains is { } domains)
        {
            errors.AddIf("Danışman", $"e-posta @{domains.Staff} ile bitmiyor", s.Advisors,
                a => IsEmail(a.Email) && !HasDomain(a.Email, domains.Staff));
        }
        var advisors = Keys(s.Advisors, a => a.StaffCode);

        // Bölüm başkanı, OBİS'te o bölümün danışmanlarından biri olmalı
        var advisorDepartments = s.Advisors.Where(a => !string.IsNullOrWhiteSpace(a.StaffCode))
            .GroupBy(a => a.StaffCode.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().DepartmentCode, StringComparer.OrdinalIgnoreCase);
        errors.AddIf("Bölüm", "bölüm başkanı o bölümün danışmanı değil", s.Departments,
            d => !string.IsNullOrWhiteSpace(d.HeadStaffCode)
                 && !(advisorDepartments.TryGetValue(d.HeadStaffCode.Trim(), out var code) && string.Equals(code, d.Code, StringComparison.OrdinalIgnoreCase)));

        // Öğrenciler
        Required(errors, "Öğrenci", s.Students, x => [x.StudentNumber, x.FirstName, x.LastName, x.DepartmentCode]);
        Duplicates(errors, "Öğrenci", "öğrenci numarası", s.Students, x => x.StudentNumber);
        errors.AddIf("Öğrenci", "bölüm kodu bilinmiyor", s.Students, x => !string.IsNullOrWhiteSpace(x.DepartmentCode) && !departments.Contains(x.DepartmentCode));
        errors.AddIf("Öğrenci", $"sınıf {MinClassYear}–{MaxClassYear} dışında", s.Students, x => x.ClassYear is < MinClassYear or > MaxClassYear);
        errors.AddIf("Öğrenci", "GANO 0–4 dışında", s.Students, x => x.Gpa is < 0 or > MaxGpa);
        errors.AddIf("Öğrenci", "AKTS negatif", s.Students, x => x.TotalEcts < 0);
        errors.AddIf("Öğrenci", "e-posta biçimi geçersiz", s.Students, x => !IsEmail(x.Email));
        if (emailDomains is { } studentDomains)
        {
            // Öğrenci e-postası öğrenci numarasıyla başlamalı: 220201034@ogr.selcuk.edu.tr
            errors.AddIf("Öğrenci", $"e-posta ogrencino@{studentDomains.Student} biçiminde değil", s.Students,
                x => IsEmail(x.Email) && !string.Equals(x.Email.Trim(), $"{x.StudentNumber?.Trim()}@{studentDomains.Student}", StringComparison.OrdinalIgnoreCase));
        }
        errors.AddIf("Öğrenci", "durum değeri bilinmiyor", s.Students, x => !Enum.IsDefined(x.Status));
        errors.AddIf("Öğrenci", "öğretim türü bilinmiyor", s.Students, x => !Enum.IsDefined(x.EducationType));
        var students = Keys(s.Students, x => x.StudentNumber);

        // Dönemler
        Required(errors, "Dönem", s.Terms, t => [t.AcademicYear]);
        Duplicates(errors, "Dönem", "yıl ve yarıyıl", s.Terms, t => $"{t.AcademicYear}/{t.Season}");
        errors.AddIf("Dönem", "başlangıç tarihi bitişten önce değil", s.Terms, t => t.StartDate >= t.EndDate);
        var terms = Keys(s.Terms, t => $"{t.AcademicYear}/{t.Season}");

        // Dersler
        Required(errors, "Ders", s.Courses, c => [c.Code, c.Name]);
        Duplicates(errors, "Ders", "ders kodu", s.Courses, c => c.Code);
        errors.AddIf("Ders", "kredi veya AKTS negatif", s.Courses, c => c.Credit < 0 || c.Ects < 0);
        var courses = Keys(s.Courses, c => c.Code);

        // Dönem sonuçları
        errors.AddIf("Dönem sonucu", "öğrenci bilinmiyor", s.TermResults, r => !students.Contains(r.StudentNumber));
        errors.AddIf("Dönem sonucu", "dönem bilinmiyor", s.TermResults, r => !terms.Contains($"{r.AcademicYear}/{r.Season}"));
        errors.AddIf("Dönem sonucu", "dönem ortalaması 0–4 dışında", s.TermResults, r => r.TermGpa is < 0 or > MaxGpa);
        errors.AddIf("Dönem sonucu", "AKTS negatif", s.TermResults, r => r.EctsEarned < 0);
        Duplicates(errors, "Dönem sonucu", "öğrenci ve dönem", s.TermResults, r => $"{r.StudentNumber}/{r.AcademicYear}/{r.Season}");

        // Ders kayıtları
        errors.AddIf("Ders kaydı", "öğrenci bilinmiyor", s.Enrollments, e => !students.Contains(e.StudentNumber));
        errors.AddIf("Ders kaydı", "ders bilinmiyor", s.Enrollments, e => !courses.Contains(e.CourseCode));
        errors.AddIf("Ders kaydı", "dönem bilinmiyor", s.Enrollments, e => !terms.Contains($"{e.AcademicYear}/{e.Season}"));
        errors.AddIf("Ders kaydı", "alış sayısı 1'den küçük", s.Enrollments, e => e.AttemptNumber < 1);
        // Sınırı aşan devamsızlık geçerli veridir (öğrenci devamsızlıktan kalmış olabilir); yalnızca negatif değer hatadır
        errors.AddIf("Ders kaydı", "devamsızlık veya sınırı negatif", s.Enrollments, e => e.AbsenceCount < 0 || e.AbsenceLimit < 0);
        Duplicates(errors, "Ders kaydı", "öğrenci, ders ve dönem", s.Enrollments, e => $"{e.StudentNumber}/{e.CourseCode}/{e.AcademicYear}/{e.Season}");

        // Danışman eşleşmeleri
        errors.AddIf("Danışman eşleşmesi", "öğrenci bilinmiyor", s.AdvisorAssignments, a => !students.Contains(a.StudentNumber));
        errors.AddIf("Danışman eşleşmesi", "danışman bilinmiyor", s.AdvisorAssignments, a => !advisors.Contains(a.StaffCode));
        Duplicates(errors, "Danışman eşleşmesi", "öğrenci", s.AdvisorAssignments, a => a.StudentNumber);

        return errors.Messages();
    }

    /// <summary>Çalışma kaydına yazılacak özet: ilk birkaç hata ve kalan sayısı.</summary>
    public static string Summarize(IReadOnlyList<string> errors, int max = 10) =>
        "OBİS verisi doğrulanamadı: " + string.Join("; ", errors.Take(max))
        + (errors.Count > max ? $"; ve {errors.Count - max} hata daha" : "") + ".";

    private static void Required<T>(ErrorCounter errors, string entity, IEnumerable<T> items, Func<T, string?[]> fields) =>
        errors.AddIf(entity, "zorunlu alan boş", items, x => fields(x).Any(string.IsNullOrWhiteSpace));

    private static void Duplicates<T>(ErrorCounter errors, string entity, string keyName, IEnumerable<T> items, Func<T, string?> key)
    {
        // Büyük/küçük harf farkı aynı kayıt sayılır (veritabanı karşılaştırması da harf duyarsızdır)
        var extra = items.Select(key).Where(k => !string.IsNullOrWhiteSpace(k))
            .GroupBy(k => k!.Trim(), StringComparer.OrdinalIgnoreCase)
            .Sum(g => g.Count() - 1);
        errors.Add(entity, $"{keyName} tekrar ediyor", extra);
    }

    private static HashSet<string> Keys<T>(IEnumerable<T> items, Func<T, string?> key) =>
        items.Select(key).Where(k => !string.IsNullOrWhiteSpace(k)).Select(k => k!.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>OBİS bölüm kodu: tam olarak 6 rakam (ör. 331100).</summary>
    public static bool IsDepartmentCode(string? value) => value is not null && DepartmentCodePattern().IsMatch(value);

    private static bool HasDomain(string email, string domain) =>
        email.Trim().EndsWith("@" + domain, StringComparison.OrdinalIgnoreCase);

    private static bool IsEmail(string? value) =>
        !string.IsNullOrWhiteSpace(value) && MailAddress.TryCreate(value, out var address) && address.Address == value.Trim()
        && address.Host.Contains('.');

    /// <summary>Kural başına sayaç; sıra ilk görülme sırasıdır.</summary>
    private sealed class ErrorCounter
    {
        private readonly List<(string Entity, string Rule, int Count)> items = [];

        public void AddIf<T>(string entity, string rule, IEnumerable<T> source, Func<T, bool> invalid) =>
            Add(entity, rule, source.Count(invalid));

        public void Add(string entity, string rule, int count)
        {
            if (count > 0)
            {
                items.Add((entity, rule, count));
            }
        }

        public IReadOnlyList<string> Messages() =>
            items.Select(i => $"{i.Entity}: {i.Count} kayıtta {i.Rule}").ToList();
    }

    [GeneratedRegex("^[0-9]{6}$")]
    private static partial Regex DepartmentCodePattern();
}

/// <summary>Kurumsal e-posta alan adları: personel (danışman, bölüm başkanı) ve öğrenci.</summary>
public sealed record ObisEmailDomains(string Staff, string Student);
