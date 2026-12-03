# Sunum ve canlı demo

Slaytlar ayrı olarak hazırlandı: [claude.ai slayt destesi – Aralık 2026](https://claude.ai/artifact/Xzrovx4DqQ3PBktvhcoEGS) (21 slayt; .pptx veya PDF olarak indirilebilir; paylaşılana kadar yalnızca sahibi açabilir). Kasım 2026'daki ilk sunum ([16 slayt](https://claude.ai/artifact/6rD4XULs1dVt1VUHVmmuDi)) Aşama 5–6 öncesini anlatır. Bu belge canlı demonun akışını, hazırlığını ve olası soruları içerir. Senaryo sonuçlarının ekran görüntüleri: [`senaryolar.md`](senaryolar.md) (Kasım 2026, Aşama 5 öncesi ekranlar).

## Hazırlık

### Bir gün önce (isteğe bağlı, ~15 dk): kabul testi

Kabul betiği yeni bir demo veritabanı ister ve veriyi değiştirir; bu yüzden sunum veritabanında değil, önceden çalıştırılır.

1. Veritabanını sıfırlayın (aşağıdaki 3. adımdaki `drop` + `update`), sahte OBİS servisini ve API'yi başlatın.
2. Depo kökünden `python tools/kabul-testi/senaryolar.py` → 53 kontrolün hepsi `OK` olmalı. Sonucu slayttaki "53" ile anlatın.
3. Ardından veritabanını yeniden sıfırlayın (sunum günü de sıfırlanır).

### Sunumdan önce (~25 dk)

1. Bilgisayarda yalnızca gerekli uygulamalar açık olsun (emülatör ~2 GB bellek ister; en az 3 GB boş bellek).
2. Docker Desktop → `docker compose up -d`.
3. Temiz demo veritabanı (demo kayıtlarının tarihleri o güne göre üretilir). İki ayrı terminalde, önce sahte OBİS servisi:
   ```bash
   cd backend
   dotnet run --project src/OgrenciDanismanlik.ObisMock   # 1. terminal, açık kalır (http://localhost:5250)

   dotnet ef database drop --force --project src/OgrenciDanismanlik.Infrastructure --startup-project src/OgrenciDanismanlik.Api
   dotnet ef database update --project src/OgrenciDanismanlik.Infrastructure --startup-project src/OgrenciDanismanlik.Api
   dotnet run --project src/OgrenciDanismanlik.Api        # 2. terminal, açık kalır
   ```
4. Web: `cd web && npm run dev`. Tarayıcıda üç ayrı profil (ya da biri gizli pencere) açın ve giriş ekranındaki **hızlı giriş** düğmeleriyle girin: öğrenci (Mehmet Yılmaz), danışman (Ayşe Kaya), bölüm başkanı (Furkan Sarı). Sistem yöneticisi için `sistem.yonetici@selcuk.edu.tr` / `Demo123!`. Yeni veritabanında her hesap ilk girişte **KVKK metnini onaylamayı** ister; bunu şimdi yapın, demoda vakit kaybettirmesin.
5. **Demo verisini tamamlayın** (yeni veritabanında hiçbir öğrencinin bilgi formu dolu değildir, net asgari ücret de boş başlar):
   - Öğrenci (Mehmet Yılmaz) → **Bilgi formum**: formu sahte bilgilerle doldurun (ör. KYK yurdu, 2 kardeş, ailenin aylık geliri), en az bir burs satırı ekleyin, bir fotoğraf yükleyin (gerçek bir kişinin fotoğrafı değil; ör. bir ikon resmi). Kaydedin.
   - Bölüm başkanı → **Bölüm ayarları** → Burs puanlaması → **Net asgari ücret** alanına bir değer girip kaydedin. Böylece burs puanı ve toplam hesaplanır.
   - Danışman olarak Mehmet Yılmaz'ın detayında burs puanı kartında toplam puanın göründüğünü ve "PDF indir"in çalıştığını kontrol edin.
6. Mobil: emülatörü açın → `adb reverse tcp:8081 tcp:8081` → `cd mobile && npx expo start --localhost` → Expo Go'da `exp://localhost:8081`. Hızlı giriş düğmesiyle öğrenci olarak girin (KVKK onayı web'de verildiyse tekrar istenmez).
7. Başka danışmanın öğrencisini not edin: bölüm başkanı görünümünde **Danışman atamaları** listesinde danışmanı Ayşe Kaya olmayan bir öğrenciyi (ör. Umut Acar) açın; adres çubuğundaki `/ogrenciler/<id>` numarasını yazın.

## Canlı demo akışı (~12 dk)

| Süre | Kim / nerede | Göster | Anlat |
| --- | --- | --- | --- |
| 1 dk | Danışman, web `/panel` | Göstergeler, dikkat gerektiren öğrenciler (GANO rozetleri), bekleyen talepler, yaklaşan randevular | Senaryo 1. Tek uyarı türü düşük GANO; eşik bölüm ayarından. Sayılar yalnızca **aktif atanmış** öğrencilerden; kural sunucuda. |
| 1 dk | Danışman, `/ogrencilerim` | **Daha fazla filtre** → ör. Bilgi formu: Doldurmuş, Burs: KYK almayanlar → **Excel'e aktar**, dosyayı açın | Filtreler birlikte çalışır; Excel aynı filtre koduyla aynı satırları verir. TC kimlik no Excel'e girmez; dışa aktarma kayda geçer. |
| 2 dk | Danışman, Mehmet Yılmaz detayı | Gri "OBS" alanı (GANO turuncu, AKTS, dönem ortalamaları, süre aşımı rozeti), uyarılar; **Not ekle**: paylaşımlı, GANO uyarısını işaretle | Senaryo 2 ve 6. OBİS'ten yalnızca toplamlar; ders, not, devamsızlık kapsam dışı. Not yazarın unvanı ve adıyla kaydedilir; işaretlenen uyarı "görüşüldü" olur. |
| 1 dk | Aynı detay, aşağı | **Burs puanı** kartı (kategori dökümü, toplam, rozetler) → **Bilgi formu** kartı → **PDF indir** | Puan hocanın değerlendirme formuna göre, 100 üzerinden. PDF fakültenin TF-ÖİŞL-13 formuyla aynı düzende; sunucuda üretilir. |
| 30 sn | Danışman, adres çubuğu | `/ogrencilerim/<başka danışmanın öğrencisi>` → "Bu öğrencinin bilgilerini görme yetkiniz yok." | Yetki arayüzde değil **sunucuda**; deneme de kayda yazılır. |
| 1 dk | Öğrenci, web `/bilgi-formum` | Fotoğraf alanı (dosyadan / **Kameradan çek**), formun bölümleri, burs satırları | Form yalnızca danışmanlık ve burs için, KVKK açık rızasıyla. Fotoğraf hiçbir açık adresten sunulmaz. Öğrenci burs puanını görmez. |
| 2 dk | Öğrenci, **mobil** | Ana sayfa → Randevu talep et → saat seç → gönder | Senaryo 3. Haftalık müsaitlik ve dolu saatler. |
| | Danışman, web `/randevular` | Talep görünür → **Başka saat öner**; Geçmiş bölümünde **tarih filtresi** | Çakışmayı veritabanı da engeller. |
| | Öğrenci, mobil | Bildirimler → öneri → Randevularım → **Kabul et** → "Onaylandı" | Bildirimde serbest açıklama yok (KVKK). |
| 1 dk | Danışman, web `/belgeler` | Bekleyen belgeyi aç → **Düzeltme iste** (not yaz) | Senaryo 4. Dosyalar diskte, veritabanında yalnızca meta bilgi; tür içerikten, boyut sunucuda denetlenir. |
| | Öğrenci, mobil Belgelerim | "Düzeltme istendi" ve danışman notu | |
| 1 dk | Bölüm başkanı, `/danisman-atama` | Bilgi notu ("atamalar OBİS'ten gelir"), danışman filtresi, **Geçmiş** | Senaryo 5. Uygulamada atama yapılmaz, OBİS kazanır. Bölüm başkanı her şeyi salt okunur görür: bir öğrenci detayı açın, "Not ekle" yok. |
| 30 sn | Bölüm başkanı, `/ayarlar` | GANO eşiğini 2.50 yap → danışman panelinde dikkat sayısı artar → 2.00'a geri al; burs puanlaması ayarları | Bölüm başkanının yazabildiği tek yer. Kurallar koda gömülü değil; değişince hemen yeniden değerlendirilir. |
| 1 dk | Sistem yöneticisi, `/senkronizasyon` | Son başarılı güncelleme, sonraki gece çalışması, **Şimdi çalıştır**, geçmiş | Senaryo 7. Veri ayrı sahte OBİS servisinden HTTP ile gelir; hata olursa veri korunur ve bildirim gelir. Sistem yöneticisi öğrenci verisi görmez. |

**Yedek plan:** Canlı ortam açılmazsa slaytlardaki ekran görüntüleriyle aynı akış anlatılır. Emülatör kilitlenirse mobil adımlar web'deki öğrenci ekranlarıyla (`/randevularim`, `/belgelerim`) yapılır. Sahte OBİS servisi kapanırsa giriş ekranı "Kimlik doğrulama servisine şu an ulaşılamıyor" der: 1. terminaldeki servisi yeniden başlatın.

## Anlatılacak ana noktalar

- **Resmî veri ile danışmanlık verisinin ayrılması:** OBİS'e hiç yazılmaz; ekranda da ayrı (gri "OBS" alanı). Danışman atamaları da OBİS'ten gelir.
- **Bilgi İşlem erişimini beklemeden geliştirme:** `IObisDataSource` soyutlaması + OBİS'i taklit eden ayrı servis; gerçek servis gelince yalnızca adres ve sözleşme uyarlanır.
- **Hoca gereksinimleri (Aşama 5–6):** 11 adımda; bilgi formu, fotoğraf, burs puanlaması, filtre/Excel, fakülte düzeninde PDF, OBİS ile giriş, kapsam dışı temizliği.
- **Yetki sunucuda, testli:** her rol için ayrı yetki testleri (ör. danışman başka danışmanın öğrencisini, bölüm başkanı başka bölümün formunu göremez; bölüm başkanı yazamaz).
- **KVKK:** bilgi formu yalnızca açık rızayla ve amaçla sınırlı; yalnızca öğrenci, aktif danışmanı ve bölüm başkanı görür; formun değerleri ve serbest metinler kayda kopyalanmaz; TC kimlik no Excel'e girmez; uygulama şifre saklamaz.
- **Çalışma yöntemi:** her adım önce plan + onay, sonra test; 147 karar gerekçesiyle kayıtlı; testlerin gerçekten hata yakaladığı mutasyonla gösterildi.

## Olası sorular ve kısa cevaplar

| Soru | Cevap |
| --- | --- |
| OBİS erişimi olmadan nasıl test ettiniz? | OBİS'i taklit eden ayrı bir sahte servisle (HTTP), testlerde ise uygulama içi sahte kaynakla (`FakeObisDataSource`). Gerçek öğrenci verisi hiç kullanılmadı. Gerçek servis gelince yalnızca adres ve sözleşme değişir. |
| Neden OBİS'i her seferinde sorgulamıyorsunuz? | Hız ve OBİS'e yük. Yerel kopya şemadaki tek bilinçli kopya; her gece güncellenir, hata olursa eski veri korunur. |
| Şifreler nasıl saklanıyor? | Saklanmıyor. Kullanıcı kurumsal e-posta ve OBİS şifresini girer; şifreyi OBİS doğrular, uygulama yalnızca "doğru/yanlış" cevabını alır. Hesap ilk girişte açılır. Oturum: 15 dakikalık JWT + refresh token; web'de refresh token httpOnly, SameSite=Strict cookie'de. |
| Neden danışman ataması uygulamada yapılamıyor? | Resmî atamanın sahibi OBİS. Uygulamada da atama olsaydı iki kaynak çelişebilirdi; senkronizasyonda her zaman OBİS kazanır. Bölüm başkanı atamaları ve geçmişi salt okunur görür (K-146). |
| Ders listesi, not, devamsızlık neden yok? | Hocamızın gereksinimiyle kapsam dışı (5.9): bunlar OBİS'in işi. Sistem yalnızca toplamları (GANO, AKTS, dönem ortalamaları) gösterir. |
| KVKK açısından ne yaptınız? | Bilgi formu yalnızca danışmanlık ve burs değerlendirmesi için, KVKK metni 3.0'daki açık rızayla. Yalnızca öğrenci, aktif danışmanı ve bölüm başkanı görür; sistem yöneticisi görmez. Formun değerleri işlem kaydına, TC kimlik no Excel'e girmez; fotoğraf ve belgeler açık adresten sunulmaz. |
| TC kimlik no neden tutuluyor? | Fakültenin basılı formunda (TF-ÖİŞL-13) var ve PDF bu düzende olmalı (K-143). Listeye ve Excel'e girmez. |
| Burs puanı nasıl hesaplanıyor? | Hocanın değerlendirme formuna göre 100 puan: kişi başı gelir (asgari ücrete oran) 40, aile ve sosyal durum 20, barınma 15, okuyan kardeş 10, öğrencinin geliri/bursu 10, GANO 5; öncelikli gruplara ek puan. Bütün değerler bölüm ayarlarından değişir; öğrenci puanını görmez. |
| Bir danışman başka öğrenciyi görebilir mi? | Hayır; kural sunucuda (`IStudentAccessPolicy`) ve her uç nokta için entegrasyon testi var. Deneme kayda "erişim reddedildi" olarak yazılır. |
| Neden .NET ve SQL Server? | Üniversitenin Microsoft altyapısıyla uyum, uzun destekli sürüm (.NET 10 LTS), EF Core ile şema kodla yönetiliyor (20 migration). |
| Kaç kullanıcıya ölçeklenir? | Bölüm ölçeğinde (yüzlerce öğrenci) rahat. Tek sunucu varsayımı var (senkronizasyon kilidi bellekte); çok sunucuya geçişte kilit veritabanına taşınır. |
| Canlıya almak için ne eksik? | Bilgi İşlem: OBİS'e salt okunur erişim ve şifre doğrulama ucunun sözleşmesi, sunucu/SSL, sistem yöneticisi e-postaları, KVKK protokolü. Kodda büyük eksik yok; ayrıntı: [`yayina-alma.md`](yayina-alma.md). |
| Testler neyi kapsıyor? | Backend 346 birim + 355 entegrasyon, web 175, mobil 116 (toplam 992, 3 Aralık 2026'da hepsi geçti); Senaryo 1–7 kabul betiği 53 kontrol. Testlerin hatayı yakaladığı, koda bilerek hata konarak (mutasyon) denendi. |
| Mobil iOS'ta çalışır mı? | Expo ile iOS'a da derlenebilir; geliştirme ve denemeler Android emülatöründe yapıldı. |
