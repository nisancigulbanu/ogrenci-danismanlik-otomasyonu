namespace OgrenciDanismanlik.ObisMock;

// Sahte OBİS servisinin JSON sözleşmesi: okulun test servisinin (https://tf.selcuk.edu.tr/testapi, openapi.json) birebir
// aynısı. Alan adları JSON'da snake_case yazılır (OgrenciNo → ogrenci_no). Servis yalnızca bu alanları verir;
// e-posta, AKTS, dönem bilgisi ve bölüm başkanı yoktur.

/// <summary>Danışmanın öğrencisi (servisteki "Ogrenci").</summary>
public sealed record OgrenciResponse(
    string OgrenciNo, string AdSoyad, string Fakulte, string Bolum, int Sinif, decimal Gano,
    bool MezunOlabilir, string OgrenimDurumu, string Uyruk);

/// <summary>Tek öğrencinin bilgileri ve danışmanı (servisteki "OgrenciDetay").</summary>
public sealed record OgrenciDetayResponse(
    string OgrenciNo, string AdSoyad, string Fakulte, string Bolum, int Sinif, decimal Gano,
    bool MezunOlabilir, string OgrenimDurumu, string Uyruk, string DanismanSicil, string? Danisman);

/// <summary>GET /danisman/{sicil}/ogrenciler. Danisman: "Unvan Ad Soyad" (personel listesinde yoksa null).</summary>
public sealed record DanismanOgrencileriResponse(
    string DanismanSicil, string? Danisman, int OgrenciSayisi, IReadOnlyList<OgrenciResponse> Ogrenciler);

public sealed record PersonelResponse(string Sicil, string Unvan, string AdSoyad, string UnvanAdSoyad);

/// <summary>GET /birim/{birimkod}/personel.</summary>
public sealed record BirimPersoneliResponse(
    string Birimkod, string? BirimAdi, string? Fakulte, int PersonelSayisi, IReadOnlyList<PersonelResponse> Personel);

/// <summary>GET /birimler satırı.</summary>
public sealed record BirimOzetiResponse(string Birimkod, string? BirimAdi, string? Fakulte, int PersonelSayisi);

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
