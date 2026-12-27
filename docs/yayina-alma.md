# Yayına alma notları

Uygulamanın üniversite sunucusuna kurulurken dikkat edilmesi gerekenler. Proje kapsamında gerçek bir sunucuya kurulum **yapılmadı**; barındırma ortamı, alan adı ve SSL sertifikası Bilgi İşlem'den beklenenler arasındadır (rapor Bölüm 15). Geliştirme kurulumu için kök [`README.md`](../README.md).

## 1. Ortam ve gizli bilgiler

- API `ASPNETCORE_ENVIRONMENT=Production` ile çalışır. Bu ortamda API belgesi (`/scalar`, `/openapi`) kapalıdır.
- Gizli bilgiler dosyada değil, ortam değişkeninde ya da sunucunun sır yöneticisinde tutulur:
  - `ConnectionStrings__Default`: üretim veritabanı (uygulamaya özel, yalnızca gerekli yetkileri olan bir SQL kullanıcısı; `sa` kullanılmaz).
  - `Jwt__SigningKey`: en az 32 karakterlik rastgele, yalnızca bu sunucuya özel bir anahtar. Değiştirilirse tüm oturumlar düşer.
- Üretimde **kapalı** olması gerekenler (varsayılan `appsettings.json` zaten böyledir): `DemoUsers:Enabled`, `Obis:SyncOnStartup`, `Database:MigrateOnStartup`; `Database:Name` boş.
- Üretimde **açık** olanlar: `Obis:NightlySync:Enabled = true` (varsayılan saat 02:00, `Academic:TimeZoneId` saat diliminde).

## 2. HTTPS, web ve mobil erişim

- Tüm trafik HTTPS üzerindendir; API HTTP isteklerini HTTPS'e yönlendirir. Refresh token cookie'si `Secure`, `HttpOnly`, `SameSite=Strict` ve yalnızca `/api/auth` yolunda gönderilir; bu yüzden HTTPS olmadan web girişi çalışmaz.
- `WebAuth:AllowedOrigins`: web arayüzünün yayınlandığı adres (ör. `https://danismanlik.ornek.edu.tr`). Listede olmayan Origin'den gelen web oturum istekleri reddedilir.
- Web: `cd web && npm run build` ile üretilen `web/dist` klasörü statik olarak sunulur. API aynı alan adında `/api` altında yayınlanırsa ek CORS ayarı gerekmez.
- Mobil: uygulama `EXPO_PUBLIC_API_URL=https://…` ile derlenir (Expo EAS veya yerel Android derlemesi). Mobil cihazların erişebilmesi için API'nin internete yalnızca HTTPS ile açılması gerekir (rapor Bölüm 15). Mağaza yayını proje kapsamında değildir.

## 3. Veritabanı

- Migration'lar sunucuda araçla değil, gözden geçirilmiş bir SQL betiğiyle uygulanır:
  ```bash
  cd backend
  dotnet ef migrations script --idempotent --project src/OgrenciDanismanlik.Infrastructure --startup-project src/OgrenciDanismanlik.Api -o migrate.sql
  ```
  `--idempotent` betiği, daha önce uygulanmış migration'ları atlar; her sürümde aynı betik güvenle çalıştırılabilir.
- Yedekleme: veritabanının düzenli tam yedeği ve belge klasörünün (aşağıda) aynı zamanda yedeklenmesi. Geri yüklemede ikisi birlikte döner; aksi halde belge kayıtları ile dosyalar uyuşmaz.
- OBİS kaynaklı tablolar her gece yenilendiği için asıl korunması gereken veri danışmanlık kayıtlarıdır (görüşme notları, randevular, belgeler, atamalar, ayarlar, audit kaydı).

## 4. Belge klasörü

- `Documents:StoragePath`: yüklenen PDF/JPG/PNG dosyalarının klasörü. Web sunucusunun statik dosya klasörünün **dışında** olmalı (dosyalar yalnızca yetkili API isteğiyle indirilir).
- Klasöre yalnızca API'yi çalıştıran hesap yazabilmeli. Dosyalar GUID adla saklanır, özgün ad veritabanındadır.
- Belgelerde virüs taraması ve saklama süresi henüz yok ("Sonraki adımlar" tablosu).

## 5. Gece senkronizasyonu ve izleme

- Senkronizasyon her gece çalışır; sonuç bölüm başkanının **OBİS senkronizasyonu** ekranında görünür (son başarılı güncelleme, sonraki çalışma, geçmiş). Hata olursa mevcut veri korunur ve bölüm başkanına bildirim gider.
- Uygulama **tek sunucu** varsayımıyla tasarlandı: aynı anda tek senkronizasyonu sağlayan kilit bellek içindedir (K-103). Birden çok sunucu çalıştırılırsa gece görevi yalnızca birinde açık bırakılmalı ya da kilit veritabanına taşınmalıdır.
- Loglar standart ASP.NET Core loglamasıyla yazılır (konsol). Sunucuda bir log hedefine (dosya, Windows olay günlüğü vb.) yönlendirilmesi önerilir. İşlem kayıtları (giriş, öğrenci kaydı görüntüleme, değişiklikler) veritabanındaki `AuditLogs` tablosundadır.
- Okunmuş bildirimler 90 gün sonra gece görevinde silinir (`Notifications:RetentionDays`).

## 6. Gerçek OBİS'e geçiş

Bilgi İşlem erişimi verildiğinde (web servis, veritabanı görünümü veya dosya):

1. Okulun öğrenci API'si (sürüm 2.1, test: `https://tf.selcuk.edu.tr/testapi`, canlı: `https://tf.selcuk.edu.tr/api`) mevcut `HttpObisDataSource` ile okunur: `Obis:Source = Http`. **Adres, API anahtarı, birim kodları, bekleme ve zaman aşımı panelden değişir** (bölüm başkanı veya sistem yöneticisi, "OBİS bağlantısı" sayfası, 9.2); ayar dosyasındaki `Obis:Http:BaseUrl`, `Obis:Http:ApiKey` ve `Obis:DepartmentCodes` yalnızca panelde kayıt yokken geçerlidir. Panelden yalnızca `Obis:AllowedHosts` listesindeki sunuculara geçilebilir (varsayılan `tf.selcuk.edu.tr`); yeni bir sunucu bu listeye eklenir. API anahtarı Data Protection ile şifreli saklandığı için üretimde `DataProtection:KeysDirectory` kalıcı (yedeklenen) bir klasöre ayarlanmalıdır; anahtar halkası kaybolursa anahtar panelden yeniden girilir. Kaynak yalnızca **okur** (GET); OBİS'e hiçbir şey yazmaz.
2. Erişim web servisi değil de veritabanı görünümü veya dosya ise `IObisDataSource`'u uygulayan yeni bir sınıf yazılır ve `DependencyInjection.cs` içindeki kaynak seçimine yeni ad eklenir.
3. Önce test ortamında anonimleştirilmiş veriyle çalıştırılır. Doğrulayıcı (zorunlu alan, tekrar, aralık, referans) hatalı veriyi yazmadan reddeder; sonuç senkronizasyon ekranında görülür.
4. Danışman eşleşmesi OBİS'te varsa senkronizasyonla gelir; bölüm yetkilisinin elle yaptığı atamalar korunur ve uyuşmazlık ekranda gösterilir (K-22).

Uygulamanın geri kalanı (servisler, ekranlar, testler) değişmez; bu, projenin başından beri korunan tasarım ilkesidir (K-2).

## 7. Kullanıcı hesapları ve giriş

Hesap açmak gerekmez (5.2, K-116): OBİS'te kaydı olan öğrenci ve danışman ilk girişte kurumsal e-posta ve OBİS şifresiyle tanınır, hesabı otomatik açılır. Uygulama şifre saklamaz; şifreyi OBİS'in kimlik doğrulama ucu doğrular (OBİS adresi + `hesap/dogrula`; okulun belgesine göre bu uç yalnızca test servisinde var, canlıda giriş yöntemi okulla netleştirilmeli). Bölüm başkanı OBİS'teki bölüm kaydından, sistem yöneticileri `Auth:SystemAdminEmails` ayarından gelir.

Canlıdan önce Bilgi İşlem'den alınması gerekenler: kimlik doğrulama ucunun adresi ve sözleşmesi (yalnızca doğru/yanlış dönmeli) ve servis anahtarı. Okulun canlı servisinde (`/api`) `hesap/dogrula` ucu yoktur, yalnızca test servisinde vardır; canlıda girişin nasıl doğrulanacağı okula sorulmalıdır.

## 8. Kuruluş öncesi kontrol listesi

- [ ] Üretim veritabanı ve uygulamaya özel SQL kullanıcısı
- [ ] `ConnectionStrings__Default`, `Jwt__SigningKey` ortam değişkenleri
- [ ] `ASPNETCORE_ENVIRONMENT=Production`; demo hesaplar ve açılış senkronizasyonu kapalı
- [ ] SSL sertifikası ve alan adı; `WebAuth:AllowedOrigins`
- [ ] Belge klasörü, izinleri ve yedeği
- [ ] Veritabanı yedekleme planı
- [ ] OBİS kimlik doğrulama ucu (aşağıdaki 7. bölüm)
- [ ] İlk OBİS adresi ayar dosyasında ya da ortam değişkeninde doğru (`Obis:Http:BaseUrl`): bölüm başkanı ilk senkronizasyonla geldiği için o çalışana kadar panelden değiştirecek kimse yoktur (K-203)
- [ ] KVKK metinlerinin (aydınlatma, öğrenci açık rıza, personel gizlilik taahhüdü, çerez; `Api/Content/kvkk-*.md`) hukuk birimince onaylanmış sürümü (`Kvkk:NoticeVersion` artırılır; kullanıcılar yeniden onaylar). Rızanın giriş şartı olması (K-189) hukuk birimine ayrıca sorulmalı
- [ ] OBİS erişimi geldiyse yeni veri kaynağı ve `Obis:Source`
