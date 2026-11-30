namespace OgrenciDanismanlik.Application.Common;

public enum ServiceError
{
    Validation,
    Forbidden,
    NotFound,

    /// <summary>Kayıt bu sırada başka biri tarafından değiştirildi (eşzamanlılık çakışması).</summary>
    Conflict
}

/// <summary>Servis sonucu: başarılıysa değer, değilse hata türü ve kullanıcıya gösterilecek Türkçe mesaj.</summary>
public sealed record ServiceResult<T>(T? Value, ServiceError? Error, string? Message)
{
    public bool Succeeded => Error is null;

    /// <summary>Uzun formlarda alan bazında doğrulama hataları (JSON alan adı → Türkçe mesaj); API'de "errors" olarak döner.</summary>
    public IReadOnlyDictionary<string, string>? FieldErrors { get; init; }

    public static ServiceResult<T> Ok(T value) => new(value, null, null);

    public static ServiceResult<T> Fail(ServiceError error, string message) => new(default, error, message);

    public static ServiceResult<T> Invalid(string message, IReadOnlyDictionary<string, string> fieldErrors) =>
        new(default, ServiceError.Validation, message) { FieldErrors = fieldErrors };
}

/// <summary>Sayfalı liste yanıtı.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize);
