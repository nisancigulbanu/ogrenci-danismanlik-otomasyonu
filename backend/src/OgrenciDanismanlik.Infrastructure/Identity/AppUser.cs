using Microsoft.AspNetCore.Identity;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Infrastructure.Identity;

/// <summary>
/// Sisteme giriş yapan kullanıcı (ASP.NET Core Identity). Domain Identity'ye bağımlı olmasın diye burada durur.
/// Öğrenci ve danışman hesapları OBİS kaydına StudentId / AdvisorId ile bağlanır; yöneticilerde ikisi de boştur.
/// </summary>
public class AppUser : IdentityUser
{
    public required string DisplayName { get; set; }
    public int? StudentId { get; set; }
    public int? AdvisorId { get; set; }

    /// <summary>Bölüm yetkilisinin sorumlu olduğu bölüm.</summary>
    public int? DepartmentId { get; set; }

    /// <summary>Yönetici şifreyi sıfırladıysa kullanıcı ilk girişte şifresini değiştirmek zorundadır.</summary>
    public bool MustChangePassword { get; set; }

    /// <summary>Onaylanan KVKK aydınlatma metni sürümü; güncel sürümden farklıysa yeniden onay istenir.</summary>
    public string? KvkkConsentVersion { get; set; }
    public DateTime? KvkkConsentAt { get; set; }

    public Student? Student { get; set; }
    public Advisor? Advisor { get; set; }
    public Department? Department { get; set; }
}
