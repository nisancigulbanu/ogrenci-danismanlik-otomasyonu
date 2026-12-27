namespace OgrenciDanismanlik.Application.Auth;

/// <summary>appsettings.json içindeki "Auth" bölümü.</summary>
public class LoginOptions
{
    public const string SectionName = "Auth";

    /// <summary>
    /// Sistem yöneticisi olarak giriş yapabilecek personel e-postaları (…@selcuk.edu.tr). Şifreleri yine OBİS doğrular;
    /// sistem yöneticisi OBİS'te danışman olarak yer almadığı için rolü buradan gelir. Şu an kullanılmıyor (liste boş, 10.1):
    /// OBİS bağlantısı ve senkronizasyon bölüm başkanındadır.
    /// </summary>
    public List<string> SystemAdminEmails { get; set; } = [];
}
