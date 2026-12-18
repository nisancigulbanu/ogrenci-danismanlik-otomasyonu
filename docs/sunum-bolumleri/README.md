# Sunum bölümleri (5 kişi)

Her dosya bir kişinin anlatacağı kısmın **özeti**dir: ne anlatılacak, hangi dosya/kod gösterilecek, olası sorular. Kişi bunu alıp kendi cümleleriyle detaylandırır. Canlı demo akışı ve genel soru-cevap: [`../sunum.md`](../sunum.md).

| Sıra | Kişi | Dosya | Konu | Süre önerisi |
| --- | --- | --- | --- | --- |
| 0 | (1. kişi açar) | bu dosya, "Ortak giriş" | Proje nedir, mimari tek slayt | 1–2 dk |
| 1 | Önyüz | [`1-onyuz.md`](1-onyuz.md) | Web (React) + mobil (Expo), ekranlar, roller | 4–5 dk |
| 2 | Arka yüz A | [`2-arkayuz-mimari-guvenlik.md`](2-arkayuz-mimari-guvenlik.md) | Katmanlı mimari, giriş/JWT, yetki, KVKK | 4–5 dk |
| 3 | Arka yüz B | [`3-arkayuz-is-kurallari-obis.md`](3-arkayuz-is-kurallari-obis.md) | API uçları, iş kuralları, OBİS ve senkronizasyon, testler | 4–5 dk |
| 4 | Veritabanı A | [`4-veritabani-sema.md`](4-veritabani-sema.md) | Tablolar, ilişkiler, normalizasyon, OBİS kopyası | 4–5 dk |
| 5 | Veritabanı B | [`5-veritabani-ef-butunluk.md`](5-veritabani-ef-butunluk.md) | EF Core, migration, kısıt/indeks, transaction, audit, dosyalar | 4–5 dk |

Sıralama veriyi "dışarıdan içeriye" anlatır: kullanıcı ekranı görür → istek API'ye gelir → kurallar çalışır → veri tabloya yazılır. Sonra canlı demo.

**Sınırlar (iki kişi aynı şeyi anlatmasın):**
- Yetki kuralı (`IStudentAccessPolicy`) → Arka yüz A. Önyüz yalnızca "arayüz gizler, güvenliğe güvenmez" der.
- OBİS → Arka yüz B *nasıl çekildiğini*, Veritabanı A *hangi tablolara düştüğünü*, Veritabanı B *transaction ile nasıl yazıldığını* anlatır.
- Randevu çakışması → Arka yüz B uygulama kontrolünü, Veritabanı B veritabanındaki benzersiz indeksi anlatır.

## Ortak giriş (açılış, ~1 dk)

- **Problem:** Danışmanlar öğrenci takibini kâğıt/Excel/e-postayla yapıyor; görüşme, randevu ve belge süreçleri dağınık.
- **Çözüm:** Danışman, öğrenci ve bölüm başkanının kullandığı web + mobil uygulama. Resmî öğrenci verisi OBİS'ten okunur, danışmanlık verisi (not, randevu, belge, bilgi formu) bizim veritabanımızda.
- **Roller:** Öğrenci, Danışman, Bölüm yetkilisi (bölüm başkanı, salt okunur), Sistem yöneticisi (öğrenci verisi görmez).
- **Mimari (tek cümle):** Web ve mobil → aynı REST API (ASP.NET Core 10) → SQL Server; API ayrıca OBİS'ten salt okunur veri çeker. Şema: kök `README.md` "Mimari" bölümündeki diyagram.
- **5 temel ilke:** OBİS salt okunur · veri kaynağı soyut · yetki sunucuda · en az yetki + KVKK · gerçek öğrenci verisi yok.
