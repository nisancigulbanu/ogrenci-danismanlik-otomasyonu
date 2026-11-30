using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Auth;

/// <summary>E-postanın türü: personel (danışman, bölüm başkanı, sistem yöneticisi) veya öğrenci.</summary>
public enum LoginEmailKind
{
    Invalid,
    Staff,
    Student
}

/// <summary>
/// Giriş kuralları. Veritabanına bağımlı değildir; birim testiyle doğrudan sınanır.
/// Rol, OBİS doğrulama servisinden değil senkronize edilmiş yerel veriden hesaplanır.
/// </summary>
public static class LoginRules
{
    public const string InvalidEmailMessage =
        "Kurumsal e-posta adresinizle giriş yapın: personel ad.soyad@selcuk.edu.tr, öğrenci ogrencino@ogr.selcuk.edu.tr.";

    /// <summary>
    /// Personel: <c>…@{staffDomain}</c>. Öğrenci: <c>{yalnızca rakamlardan oluşan no}@{studentDomain}</c>.
    /// "ogr.selcuk.edu.tr" de "selcuk.edu.tr" ile bittiği için alan adı tam eşitlikle karşılaştırılır.
    /// </summary>
    public static LoginEmailKind Classify(string? email, string staffDomain, string studentDomain)
    {
        var value = email?.Trim() ?? "";
        var at = value.LastIndexOf('@');
        if (at <= 0 || at != value.IndexOf('@') || at == value.Length - 1 || value.Any(char.IsWhiteSpace))
        {
            return LoginEmailKind.Invalid;
        }

        var local = value[..at];
        var domain = value[(at + 1)..];
        if (string.Equals(domain, studentDomain, StringComparison.OrdinalIgnoreCase))
        {
            return local.All(char.IsAsciiDigit) ? LoginEmailKind.Student : LoginEmailKind.Invalid;
        }
        if (string.Equals(domain, staffDomain, StringComparison.OrdinalIgnoreCase))
        {
            return LoginEmailKind.Staff;
        }
        return LoginEmailKind.Invalid;
    }

    /// <summary>
    /// Kullanıcının rolleri, sırası varsayılan rol önceliğidir. Bölüm başkanı bir danışmandır: Advisor + DepartmentAdmin.
    /// </summary>
    public static IReadOnlyList<string> ComputeRoles(bool isStudent, bool isAdvisor, bool isDepartmentHead, bool isSystemAdmin)
    {
        var roles = new List<string>();
        if (isStudent)
        {
            roles.Add(Roles.Student);
        }
        if (isAdvisor)
        {
            roles.Add(Roles.Advisor);
            if (isDepartmentHead)
            {
                roles.Add(Roles.DepartmentAdmin);
            }
        }
        if (isSystemAdmin)
        {
            roles.Add(Roles.SystemAdmin);
        }
        return roles;
    }

    /// <summary>
    /// Oturumun aktif rolü: istenen rol kullanıcıda varsa o, yoksa ilk rol (bölüm başkanı için "Danışman" görünümü).
    /// Rolü yoksa null (giriş yapamaz).
    /// </summary>
    public static string? ResolveActiveRole(IReadOnlyList<string> available, string? requested) =>
        requested is not null && available.Contains(requested) ? requested : available.FirstOrDefault();

    /// <summary>Kaydı silinmiş veya yatay geçişle ayrılmış öğrenci giriş yapamaz; bölümle ilişkisi bitmiştir.</summary>
    public static bool CanStudentLogIn(StudentStatus status) =>
        status is not (StudentStatus.Withdrawn or StudentStatus.TransferredOut);
}
