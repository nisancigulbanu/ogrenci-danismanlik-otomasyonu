namespace OgrenciDanismanlik.Application.Emails;

/// <summary>Kodda duran, değiştirilemeyen hazır şablon. Danışman "Kopyala" ile kendine alıp değiştirebilir.</summary>
public sealed record BuiltInEmailTemplate(string Key, string Name, string Subject, string Body);

/// <summary>Hazır mail şablonları (8.7). Alanlar ({ad} …) gönderirken her öğrenci için doldurulur.</summary>
public static class BuiltInEmailTemplates
{
    public const string KeyPrefix = "builtin:";

    public static readonly IReadOnlyList<BuiltInEmailTemplate> All =
    [
        new($"{KeyPrefix}gorusme", "Görüşmeye çağrı", "Danışmanlık görüşmesi",
            "Merhaba {ad},\n\nSizinle kısa bir danışmanlık görüşmesi yapmak istiyorum. Öğrenci Danışmanlık Sistemi'nden "
            + "uygun bir saate randevu talebi oluşturabilirsiniz.\n\nİyi çalışmalar,\n{danisman}"),
        new($"{KeyPrefix}belge", "Belge hatırlatma", "Belge yükleme hatırlatması",
            "Merhaba {ad},\n\nİstenen belgeyi henüz yüklemediğinizi görüyorum. Öğrenci Danışmanlık Sistemi'nde "
            + "\"Belgelerim\" sayfasından yükleyebilirsiniz.\n\nİyi çalışmalar,\n{danisman}"),
        new($"{KeyPrefix}bilgi-formu", "Bilgi formu hatırlatma", "Öğrenci bilgi formu",
            "Merhaba {ad},\n\nÖğrenci bilgi formunuzun şu an {formDoluluk} kadarı dolu, {formBos} kadarı eksiktir. "
            + "Eksik kalan alanları Öğrenci Danışmanlık Sistemi'nde \"Bilgi formum\" sayfasından tamamlayıp formu gönderebilirsiniz.\n\nİyi çalışmalar,\n{danisman}"),
        new($"{KeyPrefix}duyuru", "Genel duyuru", "{bolum} duyurusu",
            "Merhaba {ad},\n\n\n\nİyi çalışmalar,\n{danisman}")
    ];

    public static BuiltInEmailTemplate? Find(string? key) => All.FirstOrDefault(t => t.Key == key);
}
