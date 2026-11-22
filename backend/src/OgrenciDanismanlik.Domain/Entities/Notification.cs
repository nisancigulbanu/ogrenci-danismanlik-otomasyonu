using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Domain.Entities;

/// <summary>
/// Sistem içi bildirim (rapor F12). Alıcı bir kişidir (öğrenci veya danışman), kullanıcı hesabı değil; ya da kişi kaydı olmayan
/// sistem yöneticileri için bir rol kutusudur (RecipientRole, ör. senkronizasyon hatası). Üçünden tam olarak biri doludur.
/// Metin oluşturulduğu anki hâliyle saklanır ve danışmanın/öğrencinin yazdığı serbest açıklamaları içermez.
/// Sistemin ürettiği türetilmiş kayıt olduğu için audit log'a yazılmaz (asıl işlem zaten loglanır).
/// </summary>
public class Notification
{
    public int Id { get; set; }
    public int? RecipientStudentId { get; set; }
    public int? RecipientAdvisorId { get; set; }

    /// <summary>Rol kutusu (yalnızca "SystemAdmin"): o roldeki tüm kullanıcılar ortak görür, okundu bilgisi ortaktır.</summary>
    public string? RecipientRole { get; set; }

    /// <summary>Bildirimin ilgili olduğu tek öğrenci (özetlerde boş). Danışman listesinde, artık atanmamış öğrencininki gizlenir.</summary>
    public int? RelatedStudentId { get; set; }

    public NotificationType Type { get; set; }
    public required string Title { get; set; }
    public required string Body { get; set; }

    /// <summary>Uygulama içi yol (ör. "/randevularim").</summary>
    public required string Link { get; set; }

    /// <summary>Gün içi özet bildirimlerinin anahtarı (ör. "alerts:2026-11-21"); okunmamış özet güncellenir.</summary>
    public string? GroupKey { get; set; }

    /// <summary>Özetin birleştirilmesi için JSON (öğrenci Id'leri, uyarı türleri).</summary>
    public string? Payload { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? ReadAt { get; set; }

    public Student? RecipientStudent { get; set; }
    public Advisor? RecipientAdvisor { get; set; }
    public Student? RelatedStudent { get; set; }
}
