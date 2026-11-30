# Yayına alma notları

Uygulamanın üniversite sunucusuna kurulurken dikkat edilmesi gerekenler. Proje kapsamında gerçek bir sunucuya kurulum **yapılmadı**; barındırma ortamı, alan adı ve SSL sertifikası Bilgi İşlem'den beklenenler arasındadır (rapor Bölüm 15). Geliştirme kurulumu için kök [`README.md`](../README.md).

## 1. Ortam ve gizli bilgiler

- API `ASPNETCORE_ENVIRONMENT=Production` ile çalışır. Bu ortamda API belgesi (`/scalar`, `/openapi`) kapalıdır.
- Gizli bilgiler dosyada değil, ortam değişkeninde ya da sunucunun sır yöneticisinde tutulur:
  - `ConnectionStrings__Default`: üretim veritabanı (uygulamaya özel, yalnızca gerekli yetkileri olan bir SQL kullanıcısı; `sa` kullanılmaz).
  - `Jwt__SigningKey`: en az 32 karakterlik rastgele, yalnızca bu sunucuya özel bir anahtar. Değiştirilirse tüm oturumlar düşer.
- Üretimde **kapalı** olması gerekenler (varsayılan `appsettings.json` zaten böyledir): `DemoUsers:Enabled`, `Obis:SyncOnStartup`.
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

- Senkronizasyon her gece çalışır; sonuç sistem yöneticisinin **OBİS senkronizasyonu** ekranında görünür (son başarılı güncelleme, sonraki çalışma, geçmiş). Hata olursa mevcut veri korunur ve sistem yöneticisine bildirim gider.
- Uygulama **tek sunucu** varsayımıyla tasarlandı: aynı anda tek senkronizasyonu sağlayan kilit bellek içindedir (K-103). Birden çok sunucu çalıştırılırsa gece görevi yalnızca birinde açık bırakılmalı ya da kilit veritabanına taşınmalıdır.
- Loglar standart ASP.NET Core loglamasıyla yazılır (konsol). Sunucuda bir log hedefine (dosya, Windows olay günlüğü vb.) yönlendirilmesi önerilir. İşlem kayıtları (giriş, öğrenci kaydı görüntüleme, değişiklikler) veritabanındaki `AuditLogs` tablosundadır.
- Okunmuş bildirimler 90 gün sonra gece görevinde silinir (`Notifications:RetentionDays`).

## 6. Gerçek OBİS'e geçiş

Bilgi İşlem erişimi verildiğinde (web servis, veritabanı görünümü veya dosya):

1. Servis bir web servisiyse mevcut `HttpObisDataSource` kullanılır: `Obis:Source = Http`, `Obis:Http:BaseUrl` gerçek adrese, `Obis:Http:ApiKey` gizli ayara (ortam değişkeni) yazılır, `Obis:DepartmentCodes` bölüm kodlarıyla doldurulur. Gerçek servisin uç ve alan adları sahte servisten (`OgrenciDanismanlik.ObisMock`) farklıysa yalnızca `HttpObisDataSource` içindeki yollar ve sözleşme kayıtları uyarlanır. Kaynak yalnızca **okur** (GET); OBİS'e hiçbir şey yazmaz.
2. Erişim web servisi değil de veritabanı görünümü veya dosya ise `IObisDataSource`'u uygulayan yeni bir sınıf yazılır ve `DependencyInjection.cs` içindeki kaynak seçimine yeni ad eklenir.
3. Önce test ortamında anonimleştirilmiş veriyle çalıştırılır. Doğrulayıcı (zorunlu alan, tekrar, aralık, referans) hatalı veriyi yazmadan reddeder; sonuç senkronizasyon ekranında görülür.
4. Danışman eşleşmesi OBİS'te varsa senkronizasyonla gelir; bölüm yetkilisinin elle yaptığı atamalar korunur ve uyuşmazlık ekranda gösterilir (K-22).

Uygulamanın geri kalanı (servisler, ekranlar, testler) değişmez; bu, projenin başından beri korunan tasarım ilkesidir (K-2).

## 7. Açık eksik: kullanıcı hesaplarının açılması

Bugün hesaplar yalnızca geliştirmedeki demo verisiyle (`DemoUsers:Enabled`) oluşur. Üretimde hesap açmanın bir yolu henüz **yoktur**:

- Kurumsal giriş (SSO) Bilgi İşlem'in bilgi vermesini bekliyor (K-5); giriş ekranındaki "Okul hesabıyla giriş" düğmesi pasif.
- Sistem yöneticisinin "Kullanıcılar" ekranı bir sonraki sürüme bırakıldı. Bugün yalnızca yönetici tarafından şifre sıfırlama vardır.

Canlıya geçmeden önce ikisinden biri gerekir: (a) SSO bağlantısı — öğrenci ve danışman hesapları OBİS kaydıyla eşleşerek ilk girişte oluşur, ya da (b) sistem yöneticisi için hesap açma ekranı / OBİS'teki öğrenci ve danışmanlar için toplu hesap oluşturma (geçici şifre + ilk girişte şifre değişikliği, bu akış zaten var).

## 8. Kuruluş öncesi kontrol listesi

- [ ] Üretim veritabanı ve uygulamaya özel SQL kullanıcısı
- [ ] `ConnectionStrings__Default`, `Jwt__SigningKey` ortam değişkenleri
- [ ] `ASPNETCORE_ENVIRONMENT=Production`; demo hesaplar ve açılış senkronizasyonu kapalı
- [ ] SSL sertifikası ve alan adı; `WebAuth:AllowedOrigins`
- [ ] Belge klasörü, izinleri ve yedeği
- [ ] Veritabanı yedekleme planı
- [ ] Kullanıcı hesapları (aşağıdaki **açık eksik**e bakın)
- [ ] KVKK aydınlatma metninin hukuk birimince onaylanmış sürümü (`Kvkk:NoticeVersion` artırılır; kullanıcılar yeniden onaylar)
- [ ] OBİS erişimi geldiyse yeni veri kaynağı ve `Obis:Source`
