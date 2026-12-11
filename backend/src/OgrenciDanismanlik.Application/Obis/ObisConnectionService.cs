using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Application.Obis;

public interface IObisConnectionService
{
    Task<ServiceResult<ObisConnectionDto>> GetAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<ObisConnectionDto>> UpdateAsync(ObisConnectionRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<ObisConnectionTestResult>> TestAsync(ObisConnectionTestRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// OBİS bağlantı ayarları (9.2). Bölüm başkanı (hocanın isteği) ve sistem yöneticisi (ilk kurulumda henüz bölüm başkanı
/// yoktur: başkan OBİS senkronizasyonuyla gelir) görür ve değiştirir. Ayar tüm sistem içindir (tek satır).
/// Giriş şifreleri bu adrese gönderildiği için adres yalnızca ayar dosyasındaki izinli sunuculara ayarlanabilir.
/// Değişiklik audit log'a yazılır (IAuditedEntity); API anahtarının değeri yazılmaz, geri de verilmez.
/// </summary>
public class ObisConnectionService(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IObisConnectionEnvironment environment,
    ISecretProtector protector,
    IObisConnectionTester tester,
    TimeProvider time) : IObisConnectionService
{
    public async Task<ServiceResult<ObisConnectionDto>> GetAsync(CancellationToken cancellationToken = default)
    {
        if (!Allowed())
        {
            return Forbidden<ObisConnectionDto>();
        }
        var entity = await db.ObisConnectionSettings.AsNoTracking().SingleOrDefaultAsync(cancellationToken);
        return ServiceResult<ObisConnectionDto>.Ok(ToDto(entity));
    }

    public async Task<ServiceResult<ObisConnectionDto>> UpdateAsync(ObisConnectionRequest request, CancellationToken cancellationToken = default)
    {
        if (!Allowed())
        {
            return Forbidden<ObisConnectionDto>();
        }
        var errors = ObisConnectionRules.Validate(request, environment.AllowedHosts.ToList());
        if (errors.Count > 0)
        {
            return ServiceResult<ObisConnectionDto>.Invalid("Bağlantı ayarları kaydedilemedi; işaretli alanları düzeltin.", errors);
        }

        var entity = await db.ObisConnectionSettings.SingleOrDefaultAsync(cancellationToken);
        if (entity is null)
        {
            entity = new ObisConnectionSettings();
            // İlk kayıtta ayar dosyasındaki anahtar korunur (formda anahtar girilmediyse)
            if (environment.FileApiKey is { Length: > 0 } fileKey)
            {
                entity.ApiKeyProtected = protector.Protect(fileKey);
            }
            db.ObisConnectionSettings.Add(entity);
        }
        entity.BaseUrl = request.BaseUrl.Trim().TrimEnd('/');
        entity.DepartmentCodes = string.Join(',', ObisConnectionRules.NormalizeDepartmentCodes(request.DepartmentCodes));
        entity.RequestDelayMilliseconds = request.RequestDelayMilliseconds;
        entity.TimeoutSeconds = request.TimeoutSeconds;
        if (request.RemoveApiKey || request.ApiKey is "")
        {
            entity.ApiKeyProtected = null;
        }
        else if (!string.IsNullOrWhiteSpace(request.ApiKey))
        {
            entity.ApiKeyProtected = protector.Protect(request.ApiKey.Trim());
        }
        entity.UpdatedAt = time.GetUtcNow().UtcDateTime;
        entity.UpdatedByName = await CurrentUserNameAsync(cancellationToken);
        await db.SaveChangesAsync(cancellationToken);   // değişiklik audit log'a yazılır; anahtarın değeri maskelenir

        return ServiceResult<ObisConnectionDto>.Ok(ToDto(entity));
    }

    public async Task<ServiceResult<ObisConnectionTestResult>> TestAsync(ObisConnectionTestRequest request, CancellationToken cancellationToken = default)
    {
        if (!Allowed())
        {
            return Forbidden<ObisConnectionTestResult>();
        }
        // Sınama da yalnızca izinli sunuculara gider: panel, rastgele adreslere istek attırmak için kullanılamasın
        if (ObisConnectionRules.ValidateBaseUrl(request.BaseUrl, environment.AllowedHosts.ToList()) is { } urlError)
        {
            return ServiceResult<ObisConnectionTestResult>.Invalid(urlError, new Dictionary<string, string> { ["baseUrl"] = urlError });
        }
        var timeout = Math.Clamp(request.TimeoutSeconds, ObisConnectionRules.MinTimeoutSeconds, ObisConnectionRules.MaxTimeoutSeconds);
        var apiKey = string.IsNullOrWhiteSpace(request.ApiKey) ? await SavedApiKeyAsync(cancellationToken) : request.ApiKey.Trim();
        var result = await tester.TestAsync(ObisConnectionRules.ToBaseUri(request.BaseUrl), apiKey, timeout, cancellationToken);
        return ServiceResult<ObisConnectionTestResult>.Ok(result);
    }

    private async Task<string?> SavedApiKeyAsync(CancellationToken cancellationToken)
    {
        var entity = await db.ObisConnectionSettings.AsNoTracking().SingleOrDefaultAsync(cancellationToken);
        if (entity is null)
        {
            return environment.FileApiKey;
        }
        return entity.ApiKeyProtected is { } p ? protector.Unprotect(p) : null;
    }

    private ObisConnectionDto ToDto(ObisConnectionSettings? entity)
    {
        var allowed = environment.AllowedHosts;
        if (entity is null)
        {
            var f = environment.FileDefaults;
            return new ObisConnectionDto(f.BaseUrl, f.HasApiKey, f.DepartmentCodes, f.RequestDelayMilliseconds, f.TimeoutSeconds,
                "File", null, null, allowed, environment.DataSource, environment.DevSourceLabel);
        }
        return new ObisConnectionDto(entity.BaseUrl, entity.ApiKeyProtected is not null,
            entity.DepartmentCodes.Split(',', StringSplitOptions.RemoveEmptyEntries), entity.RequestDelayMilliseconds, entity.TimeoutSeconds,
            "Panel", entity.UpdatedAt, entity.UpdatedByName, allowed, environment.DataSource, environment.DevSourceLabel);
    }

    private async Task<string> CurrentUserNameAsync(CancellationToken cancellationToken)
    {
        if (currentUser.AdvisorId is { } advisorId
            && await db.Advisors.AsNoTracking().Where(a => a.Id == advisorId)
                .Select(a => a.Title + " " + a.FirstName + " " + a.LastName).SingleOrDefaultAsync(cancellationToken) is { } name)
        {
            return name.Trim();
        }
        return currentUser.IsInRole(Roles.SystemAdmin) ? "Sistem yöneticisi" : "Bilinmiyor";
    }

    private bool Allowed() => currentUser.IsInRole(Roles.DepartmentAdmin) || currentUser.IsInRole(Roles.SystemAdmin);

    private static ServiceResult<T> Forbidden<T>() =>
        ServiceResult<T>.Fail(ServiceError.Forbidden, "OBİS bağlantı ayarlarını yalnızca bölüm başkanı ve sistem yöneticisi görebilir.");
}
