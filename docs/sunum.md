# Sunum ve canlı demo

Slaytlar ayrı olarak hazırlandı: [claude.ai slayt destesi](https://claude.ai/artifact/6rD4XULs1dVt1VUHVmmuDi) (16 slayt; .pptx veya PDF olarak indirilebilir; paylaşılana kadar yalnızca sahibi açabilir). Bu belge canlı demonun akışını, hazırlığını ve olası soruları içerir. Senaryo sonuçlarının ekran görüntüleri: [`senaryolar.md`](senaryolar.md).

## Hazırlık (sunumdan önce, ~15 dk)

1. Bilgisayarda yalnızca gerekli uygulamalar açık olsun (emülatör ~2 GB bellek ister; en az 3 GB boş bellek).
2. Docker Desktop → `docker compose up -d`.
3. Temiz demo veritabanı (demo kayıtlarının tarihleri o güne göre üretilir):
   ```bash
   cd backend
   dotnet ef database drop --force --project src/OgrenciDanismanlik.Infrastructure --startup-project src/OgrenciDanismanlik.Api
   dotnet ef database update --project src/OgrenciDanismanlik.Infrastructure --startup-project src/OgrenciDanismanlik.Api
   dotnet run --project src/OgrenciDanismanlik.Api
   ```
4. Web: `cd web && npm run dev` (sahte OBİS servisi `dotnet run --project src/OgrenciDanismanlik.ObisMock` da açık olmalı). Tarayıcıda dört ayrı profil/sekme: `ayse.kaya@selcuk.edu.tr`, `220201034@ogr.selcuk.edu.tr`, `furkan.sari2@selcuk.edu.tr` (bölüm başkanı; menüden "Bölüm başkanı görünümüne geç"), `sistem.yonetici@selcuk.edu.tr` ile — şifre `Demo123!` — **bir kez giriş yapıp KVKK metnini onaylayın** (yeni veritabanında ilk girişte istenir; demoda vakit kaybettirmesin).
5. Mobil: emülatörü açın → `adb reverse tcp:8081 tcp:8081` → `cd mobile && npx expo start --localhost` → Expo Go'da `exp://localhost:8081`. Öğrenci (`220201034@ogr.selcuk.edu.tr`) olarak giriş yapın.
6. İsteğe bağlı kanıt: başka bir terminalde `python tools/kabul-testi/senaryolar.py` **çalıştırmayın** (veriyi değiştirir); sonucu slayttaki "56/56" ile anlatın.
7. Başka danışmanın öğrencisinin kimliğini not edin (bölüm yetkilisinin "Danışman atama" listesinde Ayşe Kaya dışında bir danışmanın öğrencisi; adres çubuğunda `/ogrencilerim/<id>` için).

## Canlı demo akışı (~10 dk)

| Süre | Kim / nerede | Göster | Anlat |
| --- | --- | --- | --- |
| 1 dk | Danışman, web `/panel` | Göstergeler, dikkat gerektiren öğrenciler, bekleyen talepler, yaklaşan randevular | Senaryo 1. Sayılar yalnızca **aktif atanmış** öğrencilerden; kural sunucuda. |
| 1 dk | Danışman, `/ogrencilerim` | "Yılmaz" araması, "Dikkat" filtresi | Liste ve panel aynı kuralı kullanır. |
| 2 dk | Danışman, Mehmet Yılmaz detayı | Gri "OBS" alanı (GANO turuncu, devamsızlık sınıra yakın, eksik zorunlu dersler), uyarılar; **Not ekle**: paylaşımlı, GANO uyarısını işaretle | Senaryo 2 ve 6. OBİS verisi salt okunur ve ayrı görünür; işaretlenen uyarı "görüşüldü" olur; kayıt audit'e yazılır. |
| 30 sn | Danışman, adres çubuğu | `/ogrencilerim/<başka danışmanın öğrencisi>` → "Bu öğrencinin bilgilerini görme yetkiniz yok." | Yetki arayüzde değil **sunucuda**; menüden gizlemek yetmez. |
| 2 dk | Öğrenci, **mobil** | Ana sayfa → Randevu talep et → saat seç → gönder | Senaryo 3. Haftalık müsaitlik ve dolu saatler. |
| | Danışman, web `/randevular` | Talep görünür → **Başka saat öner** | Çakışmayı veritabanı da engeller. |
| | Öğrenci, mobil | Bildirimler → öneri → Randevularım → **Kabul et** → "Onaylandı" | Bildirimde serbest açıklama yok (KVKK). |
| 1 dk | Danışman, web `/belgeler` | Bekleyen belgeyi aç → **Düzeltme iste** (not yaz) | Senaryo 4. Dosyalar diskte, veritabanında yalnızca meta bilgi; tür ve boyut sunucuda denetlenir. |
| | Öğrenci, mobil Belgelerim | "Düzeltme istendi" ve danışman notu | |
| 1 dk | Bölüm yetkilisi, `/danisman-atama` | Danışmanı olmayanlar filtresi, toplu atama, danışmanın öğrenci sayısı | Senaryo 5. Aynı anda tek aktif atama (veritabanı garantisi); eski notlar yeni danışmana görünür. |
| 30 sn | Bölüm yetkilisi, `/ayarlar` | GANO eşiğini 2.50 yap → danışman panelinde dikkat sayısı artar → 2.00'a geri al | Kurallar ayarlanabilir; değişince hemen yeniden değerlendirilir. |
| 1 dk | Sistem yöneticisi, `/senkronizasyon` | Son başarılı güncelleme, sonraki gece çalışması, **Şimdi çalıştır**, geçmiş | Senaryo 7. Hata olursa veri korunur ve bildirim gelir (slayttaki ekran görüntüsü: "2 çalışma üst üste başarısız"). |

**Yedek plan:** Canlı ortam açılmazsa [`senaryolar.md`](senaryolar.md)'deki ekran görüntüleriyle aynı akış anlatılır. Emülatör kilitlenirse mobil adımlar web'deki öğrenci ekranlarıyla (`/randevularim`, `/belgelerim`) yapılır.

## Anlatılacak ana noktalar

- **Resmi veri ile danışmanlık verisinin ayrılması:** OBİS'e hiç yazılmaz; ekranda da ayrı (gri "OBS" alanı).
- **Bilgi İşlem erişimini beklemeden geliştirme:** `IObisDataSource` soyutlaması + sahte kaynak; erişim gelince tek sınıf yazılır.
- **Yetki sunucuda, testli:** her rol için ayrı yetki testleri (ör. danışman başka danışmanın öğrencisini, öğrenci paylaşılmamış notu göremez).
- **KVKK:** hassas alanlar modelde yok, audit kaydı, serbest metinler bildirime ve audit'e kopyalanmaz, okunmuş bildirimler 90 gün sonra silinir.
- **Çalışma yöntemi:** her adım önce plan + onay, sonra test; 106 karar gerekçesiyle kayıtlı; testlerin gerçekten hata yakaladığı mutasyonla gösterildi.

## Olası sorular ve kısa cevaplar

| Soru | Cevap |
| --- | --- |
| OBİS erişimi olmadan nasıl test ettiniz? | Gerçekçi sahte veri üreten kaynakla (`FakeObisDataSource`). Veri erişimi bir arayüzün arkasında; gerçek kaynak gelince yalnızca o sınıf değişir. Gerçek öğrenci verisi hiç kullanılmadı. |
| Neden OBİS'i her seferinde sorgulamıyorsunuz? | Hız ve OBİS'e yük. Yerel kopya şemadaki tek bilinçli kopya; her gece güncellenir, hata olursa eski veri korunur. |
| Bir danışman başka öğrenciyi görebilir mi? | Hayır; kural sunucuda (`IStudentAccessPolicy`) ve her uç nokta için entegrasyon testi var. Denemesi audit'e "erişim reddedildi" olarak yazılır. |
| KVKK açısından ne yaptınız? | En az veri (TC, adres, telefon, sağlık yok), aydınlatma metni ve onayı, audit, bildirimlerde serbest metin yok, eski bildirimlerin silinmesi, sistem yöneticisinin öğrenci verisi görmemesi. |
| Şifreler nasıl saklanıyor, oturum nasıl? | ASP.NET Core Identity ile hash. Kısa ömürlü JWT + refresh token; web'de refresh token httpOnly, Secure, SameSite=Strict cookie'de, access token yalnızca bellekte. |
| Neden .NET ve SQL Server? | Üniversitenin Microsoft altyapısıyla uyum, uzun destekli sürüm (.NET 10 LTS), EF Core ile şema kodla yönetiliyor (migration). |
| Kaç kullanıcıya ölçeklenir? | Bölüm ölçeğinde (yüzlerce öğrenci) rahat. Tek sunucu varsayımı var (senkronizasyon kilidi bellekte); çok sunucuya geçişte kilit veritabanına taşınır. |
| Canlıya almak için ne eksik? | Bilgi İşlem: OBİS erişimi, sunucu/SSL, kurumsal giriş. Kodda: kullanıcı hesaplarının açılması (SSO ya da yönetici ekranı). Ayrıntı: [`yayina-alma.md`](yayina-alma.md). |
| Testler neyi kapsıyor? | Backend 248 birim + 224 entegrasyon, web 141, mobil 90; Senaryo 1–7 kabul betiği 56 kontrol. Testlerin hatayı yakaladığı, koda bilerek hata konarak (mutasyon) denendi. |
| Mobil iOS'ta çalışır mı? | Expo ile iOS'a da derlenebilir; geliştirme ve denemeler Android emülatöründe yapıldı. |
