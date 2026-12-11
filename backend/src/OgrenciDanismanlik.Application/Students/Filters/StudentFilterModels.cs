namespace OgrenciDanismanlik.Application.Students.Filters;

/// <summary>Özel filtre alanının türü (8.3): değer kutusu ve izinli işlemler buna göre değişir.</summary>
public enum FilterFieldType
{
    Number,
    Date,
    Boolean,
    Choice
}

/// <summary>
/// Özel filtre işlemi. Sorguda kısa adıyla yazılır (eq, ne, gt, gte, lt, lte, between, in, nin, empty).
/// "empty" (cevaplanmamış) yalnızca boş kalabilen alanlarda vardır.
/// </summary>
public enum FilterOperator
{
    Eq,
    Ne,
    Gt,
    Gte,
    Lt,
    Lte,
    Between,
    In,
    NotIn,
    Empty
}

/// <summary>Seçenekli alanın bir seçeneği: sorguda kullanılan değer ve Türkçe adı.</summary>
public sealed record FilterOption(string Value, string Label);

/// <summary>İşlemin sorgudaki kısa adı ve ekranda görünen adı ("gte" → "≥").</summary>
public sealed record FilterOperatorInfo(string Key, string Label);

/// <summary>
/// Kataloğun bir alanı (8.3). Web ve mobil alan listesini, işlemleri, seçenekleri ve sınırları buradan alır;
/// kendileri tutmaz (tek kaynak). IsObis: OBİS'ten gelen salt okunur veri (arayüzde kilit ikonlu "OBS").
/// Decimals: sayıda izin verilen ondalık basamak (GANO 2, tutarlar 2, diğerleri 0). Unit: "₺", "%", "yaş" gibi.
/// </summary>
public sealed record FilterFieldInfo(
    string Key,
    string Label,
    string Group,
    bool IsObis,
    FilterFieldType Type,
    IReadOnlyList<string> Operators,
    IReadOnlyList<FilterOption>? Options,
    decimal? Min,
    decimal? Max,
    int Decimals,
    string? Unit);

/// <summary>GET /api/students/filter-fields yanıtı: alanlar (gruplarıyla) ve işlem adları.</summary>
public sealed record StudentFilterCatalogResponse(
    IReadOnlyList<FilterFieldInfo> Fields,
    IReadOnlyList<FilterOperatorInfo> Operators,
    int MaxConditions);

/// <summary>
/// Ayrıştırılmış ve doğrulanmış koşul. Values alanın değer türündedir (int, decimal, DateOnly, bool ya da enum);
/// "between" için [alt, üst], "empty" için boştur. Raw: sorgudaki hali (işlem kaydı için).
/// </summary>
public sealed record StudentFilterCondition(string Field, FilterOperator Operator, IReadOnlyList<object> Values, string Raw);
