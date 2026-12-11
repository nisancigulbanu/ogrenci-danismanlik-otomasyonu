namespace OgrenciDanismanlik.Application.Auditing;

/// <summary>Kritik işlemleri AuditLogs tablosuna yazar (KVKK izlenebilirliği). IP adresi istekten otomatik alınır.</summary>
public interface IAuditLogger
{
    Task LogAsync(
        string action,
        string? userId = null,
        string? entityType = null,
        string? entityId = null,
        string? details = null,
        CancellationToken cancellationToken = default);
}

/// <summary>Audit log eylem adları; tek yerde tutulur ki raporlamada tutarlı olsun.</summary>
public static class AuditActions
{
    public const string LoginSucceeded = "LoginSucceeded";
    public const string LoginFailed = "LoginFailed";
    public const string AccountLockedOut = "AccountLockedOut";
    public const string Logout = "Logout";
    public const string RefreshTokenReuseDetected = "RefreshTokenReuseDetected";
    // Şifre artık uygulamada tutulmuyor (5.2); bu iki işlem yalnızca eski kayıtlarda görünür
    public const string PasswordChanged = "PasswordChanged";
    public const string PasswordReset = "PasswordReset";
    public const string KvkkConsentGiven = "KvkkConsentGiven";

    /// <summary>Öğrenci açık rızasını geri aldı (9.3); bilgi formu, burs bilgileri ve fotoğraf silindi.</summary>
    public const string KvkkConsentWithdrawn = "KvkkConsentWithdrawn";
    public const string RoleSwitched = "RoleSwitched";
    public const string StudentViewed = "StudentViewed";
    public const string StudentAccessDenied = "StudentAccessDenied";

    /// <summary>Sistem yöneticisi OBİS senkronizasyonunu elle başlattı.</summary>
    public const string SyncTriggered = "SyncTriggered";

    /// <summary>Filtrelenmiş öğrenci listesinin Excel'e aktarılması (5.8); detayda satır sayısı ve filtreler.</summary>
    public const string StudentListExported = "StudentListExported";

    /// <summary>
    /// Görüşme notlarının Excel'e aktarılması (8.4); detayda görüşme ve öğrenci sayısı, tarih aralığı ve filtreler.
    /// Not metinleri kayda yazılmaz.
    /// </summary>
    public const string MeetingNotesExported = "MeetingNotesExported";

    /// <summary>
    /// Bölümün döneme göre görüşme saatlerinin bölüm başkanınca Excel / PDF olarak alınması (8.5, EntityId = bölüm Id);
    /// detayda biçim, dönem ve danışman sayıları.
    /// </summary>
    public const string DepartmentAvailabilityExported = "DepartmentAvailabilityExported";

    /// <summary>Öğrencinin yüklediği belgenin indirilmesi / görüntülenmesi (EntityId = belge Id).</summary>
    public const string DocumentDownloaded = "DocumentDownloaded";

    /// <summary>Öğrenci bilgi formunun PDF çıktısı (6.1, danışman / bölüm yetkilisi); formun değerleri yazılmaz.</summary>
    public const string InfoFormPdfExported = "InfoFormPdfExported";

    // Kayıt değişiklikleri (AuditSaveChangesInterceptor otomatik yazar)
    public const string Created = "Created";
    public const string Updated = "Updated";
    public const string Deleted = "Deleted";

    /// <summary>
    /// Danışmanın öğrencilere mail göndermesi (8.7, EntityId = gönderim); detayda öğrenci ve mail sayısı, adres seçimi,
    /// şablon ve alıcı seçimi (filtreler). Konu ve metin kayda yazılmaz.
    /// </summary>
    public const string EmailSent = "EmailSent";

    /// <summary>Dönem / yıl sonu arşiv paketinin (ZIP) dışa aktarılması; dosya ve öğrenci sayıları yazılır.</summary>
    public const string ArchiveExported = "ArchiveExported";
}
