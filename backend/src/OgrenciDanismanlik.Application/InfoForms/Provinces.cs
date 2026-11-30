namespace OgrenciDanismanlik.Application.InfoForms;

public sealed record ProvinceItem(int Code, string Name);

/// <summary>
/// Türkiye'nin 81 ili, plaka koduna göre. Formda il plaka koduyla saklanır (yazım farkı olmasın, filtrelenebilsin);
/// adı ekranda bu listeden gösterilir. Liste değişmeyen bir başvuru verisi olduğu için kodda tutulur.
/// </summary>
public static class Provinces
{
    public static readonly IReadOnlyList<ProvinceItem> All = new[]
    {
        "Adana", "Adıyaman", "Afyonkarahisar", "Ağrı", "Amasya", "Ankara", "Antalya", "Artvin", "Aydın", "Balıkesir",
        "Bilecik", "Bingöl", "Bitlis", "Bolu", "Burdur", "Bursa", "Çanakkale", "Çankırı", "Çorum", "Denizli",
        "Diyarbakır", "Edirne", "Elazığ", "Erzincan", "Erzurum", "Eskişehir", "Gaziantep", "Giresun", "Gümüşhane", "Hakkâri",
        "Hatay", "Isparta", "Mersin", "İstanbul", "İzmir", "Kars", "Kastamonu", "Kayseri", "Kırklareli", "Kırşehir",
        "Kocaeli", "Konya", "Kütahya", "Malatya", "Manisa", "Kahramanmaraş", "Mardin", "Muğla", "Muş", "Nevşehir",
        "Niğde", "Ordu", "Rize", "Sakarya", "Samsun", "Siirt", "Sinop", "Sivas", "Tekirdağ", "Tokat",
        "Trabzon", "Tunceli", "Şanlıurfa", "Uşak", "Van", "Yozgat", "Zonguldak", "Aksaray", "Bayburt", "Karaman",
        "Kırıkkale", "Batman", "Şırnak", "Bartın", "Ardahan", "Iğdır", "Yalova", "Karabük", "Kilis", "Osmaniye",
        "Düzce"
    }.Select((name, index) => new ProvinceItem(index + 1, name)).ToList();

    public static bool IsValid(int code) => code is >= 1 and <= 81;

    public static string? NameOf(int? code) => code is { } c && IsValid(c) ? All[c - 1].Name : null;
}
