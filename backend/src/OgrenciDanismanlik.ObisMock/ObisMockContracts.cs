namespace OgrenciDanismanlik.ObisMock;

// Sahte OBİS servisinin JSON sözleşmesi: okulun öğrenci API'sinin (sürüm 2.1, https://tf.selcuk.edu.tr/testapi,
// openapi.json) birebir aynısı. Alan adları JSON'da snake_case yazılır (OgrenciNo → ogrenci_no).

/// <summary>Öğrenci (servisteki "Ogrenci").</summary>
public sealed record OgrenciResponse(
    string OgrenciNo, string Ad, string Soyad, string Cinsiyet, string Fakulte, string? Birimkod, string Bolum,
    string OgretimTuru, string OkulTuru, int Sinif, decimal Gano, decimal Akts, string OgrenimDurumu, string Uyruk);

/// <summary>GET /ogrenci/{ogrenci_no}: öğrenci ve danışmanı (servisteki "OgrenciDetay").</summary>
public sealed record OgrenciDetayResponse(
    string OgrenciNo, string Ad, string Soyad, string Cinsiyet, string Fakulte, string? Birimkod, string Bolum,
    string OgretimTuru, string OkulTuru, int Sinif, decimal Gano, decimal Akts, string OgrenimDurumu, string Uyruk,
    string? Danisman, string? DanismanEposta);

/// <summary>GET /danisman/{eposta}.</summary>
public sealed record DanismanOgrencileriResponse(
    string UnvanAdSoyad, string Eposta, int OgrenciSayisi, IReadOnlyList<OgrenciResponse> Ogrenciler);

/// <summary>Bölümün danışmanı. E-posta henüz eşleştirilmemişse null.</summary>
public sealed record BirimDanismaniResponse(string UnvanAdSoyad, string? Eposta, int OgrenciSayisi);

/// <summary>GET /birim/{birimkod}/danismanlar.</summary>
public sealed record BirimDanismanlariResponse(
    string Birimkod, string Bolum, string Fakulte, int DanismanSayisi, IReadOnlyList<BirimDanismaniResponse> Danismanlar);

/// <summary>Bölüm ayarı: birim kodu ve bölüm başkanı.</summary>
public sealed record BolumAyariResponse(
    string Birimkod, string Bolum, string Fakulte, string? BolumBaskani, string? BolumBaskaniEposta, string? SonGuncelleme);

/// <summary>GET /ayarlar.</summary>
public sealed record AyarlarResponse(string? SonGuncelleme, IReadOnlyList<BolumAyariResponse> Bolumler);

/// <summary>POST /hesap/dogrula gövdesi. Şifre adres satırında değil gövdede gider.</summary>
public sealed record HesapDogrulamaIstegi(string? Eposta, string? Sifre);

/// <summary>Yalnızca doğru/yanlış; hesabın var olup olmadığı ayrıca belirtilmez.</summary>
public sealed record HesapDogrulamaYaniti(string Eposta, bool Dogrulandi);

/// <summary>404 gövdesi: {"detail": "..."}.</summary>
public sealed record HataResponse(string Detail);

/// <summary>GET /health.</summary>
public sealed record SaglikResponse(
    string Durum, string Surum, DateTimeOffset VeriYuklenmeZamani, IReadOnlyDictionary<string, int> KayitSayilari,
    bool ApiAnahtariGerekli, string? VeriHatasi);
