# Öğrenci Danışmanlık Otomasyonu

Akademik danışmanların öğrencilerini takip ettiği; görüşme, randevu ve belge süreçlerini yönettiği web ve mobil uygulama (Selçuk Üniversitesi, bitirme projesi). Ayrıntılı gereksinimler ve senaryolar: [proje raporu](Ogrenci_Danismanlik_Otomasyonu_Proje_Raporu.md).

![Danışman paneli](docs/senaryolar/web-s1-panel-1440.png)

## Neler yapılabiliyor

| Rol | Web | Mobil |
| --- | --- | --- |
| **Öğrenci** | Ana sayfa (danışman, akademik özet, yaklaşan randevu, belge durumu, paylaşılan notlar), randevu talebi ve önerilen saati kabul, belge yükleme ve düzeltilmiş sürüm, bildirimler | Aynı işler |
| **Danışman** | Panel (dikkat gerektiren öğrenciler, bekleyen talepler, yaklaşan randevular, planlanan görüşmeler), öğrenci listesi ve detay (OBİS bilgileri, dönem ortalamaları, GANO uyarısı, bilgi formu, burs puanı), görüşme notları, randevu yönetimi ve haftalık müsaitlik, belge inceleme | Panel, öğrenciler, detay, not ekleme/düzenleme, randevular, belgeler, bildirimler |
| **Bölüm yetkilisi** | Bölüm öğrencilerinin temel listesi, danışman atamalarını görme (salt okunur; atamalar OBİS'ten gelir), bölüm ayarları (GANO eşiği, mezuniyet AKTS'si, burs puanlaması), OBİS bağlantısı ve senkronizasyonu ("Şimdi çalıştır", çalışma geçmişi, hata bildirimi) | — (yönetim yalnızca web) |

Tüm senaryoların uçtan uca denenmesi ve ekran görüntüleri: [`docs/senaryolar.md`](docs/senaryolar.md).

## Temel ilkeler

1. **OBİS salt okunurdur.** Resmi öğrenci verisinin sahibi OBİS'tir; sistem OBİS'e hiçbir zaman yazmaz. OBİS verisi yalnızca gece senkronizasyonuyla yerel veritabanına kopyalanır.
2. **Veri kaynağı soyutlanmıştır.** OBİS erişimi `IObisDataSource` arayüzünün arkasındadır. Geliştirmede okulun test servisi (`https://tf.selcuk.edu.tr/testapi`, veriler kurgusal) HTTP ile okunur (`HttpObisDataSource`); canlıya geçerken yalnızca adres değişir. Testler okula istek göndermez.
3. **Yetki sunucuda denetlenir.** "Danışman yalnızca aktif olarak atanmış öğrencilerini görür" gibi kurallar API'de uygulanır; web ve mobil yalnızca arayüzü gizler.
4. **En az yetki ve KVKK.** Öğrenci bilgi formundaki kişisel ve sağlık verileri (TC kimlik no dahil) açık rızayla, yalnızca danışmanlık ve burs değerlendirmesi için tutulur; yalnızca öğrenci, aktif danışmanı ve bölüm başkanı görür, TC Excel'e girmez. Giriş, öğrenci kaydı görüntüleme ve kayıt değişiklikleri işlem kaydına (audit) yazılır; serbest metinler kayda kopyalanmaz.
5. **Gerçek öğrenci verisi kullanılmaz.** Tüm demo ve test verisi üretilmiştir.

Kararların gerekçeleriyle tam listesi: [`docs/kararlar.md`](docs/kararlar.md) (K-1 … K-120).

## Mimari

```mermaid
flowchart LR
    subgraph İstemciler
        W["Web<br/>React + TypeScript"]
        M["Mobil<br/>Expo (React Native)"]
    end
    subgraph Backend["Backend (ASP.NET Core 10)"]
        API["Api<br/>controller, kimlik doğrulama"]
        APP["Application<br/>iş kuralları, yetki"]
        DOM["Domain<br/>entity ve enum"]
        INF["Infrastructure<br/>EF Core, dosya, OBİS, gece görevi"]
    end
    DB[("SQL Server")]
    FS[["Belge klasörü"]]
    OBIS["OBİS web servisi<br/>(geliştirmede okulun test servisi)"]
    W -- "REST / JSON" --> API
    M -- "REST / JSON" --> API
    API --> APP --> DOM
    INF --> APP
    INF --> DB
    INF --> FS
    INF -- "HTTP, salt okunur" --> OBIS
```

| Klasör | İçerik |
| --- | --- |
| `backend/src/*.Api` | Controller'lar, JWT ve refresh token, Origin denetimi, OpenAPI |
| `backend/src/*.Application` | Servisler, DTO'lar, yetki kuralları (`IStudentAccessPolicy`), saf iş kuralları |
| `backend/src/*.Domain` | Entity'ler ve enum'lar (bağımlılıksız) |
| `backend/src/*.Infrastructure` | `DbContext`, migration'lar, `IObisDataSource` implementasyonları, senkronizasyon ve gece görevi, dosya depolama |
| `backend/tests` | xUnit birim testleri ve `WebApplicationFactory` ile API/yetki testleri |
| `web/` | Vite + React + TypeScript |
| `mobile/` | Expo (React Native) + TypeScript, expo-router |
| `tools/kabul-testi/` | Senaryo 1–7 kabul betiği (Python, ek paket yok) |
| `docs/` | Yol haritası, karar kaydı, adım planları, senaryo sonuçları, yayına alma, sunum |
| `Danışmanlık Otomasyonu Ekranları-png/` | Arayüz tasarım referansları |

## Gereksinimler

- .NET 10 SDK (yeni migration eklemek için ayrıca `dotnet-ef`: `dotnet tool install --global dotnet-ef`)
- Node.js 22+
- Docker Desktop (geliştirme veritabanı için)
- Mobil için: Android Studio emülatörü (ör. Pixel, API 34) ve emülatörde **Expo Go**
- İsteğe bağlı: Python 3.10+ (kabul betiği)

## Kurulum (geliştirme)

### 1. Veritabanı

```bash
cp .env.example .env          # şifreyi değiştirin (en az 8 karakter; büyük/küçük harf, rakam, sembol)
docker compose up -d          # SQL Server 1433 portunda; Mailpit (sahte mail sunucusu) 1025, arayüzü http://localhost:8025
```

Çalıştığını anlamak için: `docker ps` çıktısında `ogrenci-danismanlik-mssql` "healthy" görünmeli.

### 2. Gizli ayarlar (repoya girmez)

```bash
cd backend
dotnet user-secrets set "ConnectionStrings:Default" "Server=localhost,1433;Database=OgrenciDanismanlik;User Id=sa;Password=<.env'deki şifre>;TrustServerCertificate=True" --project src/OgrenciDanismanlik.Api
dotnet user-secrets set "Jwt:SigningKey" "<en az 32 karakterlik rastgele bir metin>" --project src/OgrenciDanismanlik.Api
```

### 3. Backend

```bash
dotnet run --project src/OgrenciDanismanlik.Api
```

İlk açılışta API kendi kendine:

1. bilgisayarınızdaki SQL Server'da `OgrenciDanismanlik_Okul` veritabanını ve tabloları kurar,
2. bölüm başkanı, danışman ve öğrencileri okulun test servisinden çeker (yaklaşık 8 istek, 5-10 saniye; veriler kurgusaldır),
3. örnek görüşme notlarını, randevuları, müsaitlik saatlerini, belgeleri ve bildirimleri ekler.

Sonraki açılışlarda veritabanı dolu olduğu için okula yeniden istek gitmez; yalnızca girişlerde şifre doğrulanır. Çalıştığını anlamak için: http://localhost:5249/scalar adresinde API belgesi açılmalı.

**Okulun servisi kapalıysa (yedek):** Uygulama içi sahte veriyle, ayrı bir veritabanında (`OgrenciDanismanlik_Yedek`) çalıştırılabilir. Hızlı giriş düğmeleri bu modda geçmez; adres elle yazılır, şifre herkes için `Yedek2026!`: `ayse.kaya@selcuk.edu.tr` (danışman), `furkan.sari2@selcuk.edu.tr` (bölüm başkanı), `220201034@ogr.selcuk.edu.tr` (öğrenci).

```bash
dotnet run --project src/OgrenciDanismanlik.Api --launch-profile yedek
```

**Baştan başlamak** (örnek kayıtların tarihlerini tazelemek için de): API'yi kapatın, `dotnet ef database drop --force --project src/OgrenciDanismanlik.Infrastructure --startup-project src/OgrenciDanismanlik.Api`, sonra API'yi yeniden başlatın. Okula yeniden yaklaşık 8 istek gider; art arda yapmayın.

### 4. Web (ayrı terminal, backend çalışırken)

```bash
cd web
npm install
npm run dev                   # http://localhost:5173 — /api istekleri Vite proxy ile backend'e gider
```

### 5. Mobil (ayrı terminal, backend çalışırken)

```bash
cd mobile
npm install
adb reverse tcp:8081 tcp:8081 # emülatörün Metro'ya ulaşması için
npx expo start --localhost    # emülatördeki Expo Go'da: exp://localhost:8081
```

Emülatörde bilgisayarın `localhost`'u `10.0.2.2`'dir; mobil API'ye varsayılan olarak `http://10.0.2.2:5249` ile bağlanır. Fiziksel cihazda `EXPO_PUBLIC_API_URL` ortam değişkeniyle bilgisayarın ağ adresi verilir (ör. `http://192.168.1.20:5249`).

## Demo hesaplar (yalnızca geliştirme)

Giriş **kurumsal e-posta** ve **OBİS şifresiyle** yapılır. Uygulama şifre saklamaz; geliştirmede şifreyi okulun test servisi doğrular. Hesap ilk girişte otomatik açılır ve KVKK aydınlatma metninin onaylanması istenir. Rol, OBİS'ten gelen kayda göre belirlenir. Kişiler ve şifreler okulun test verileri sayfasındandır, kurgusaldır.

| E-posta | Rol | Şifre |
| --- | --- | --- |
| `233301905@ogr.selcuk.edu.tr` (Elif Yıldırım) | Öğrenci | `Ogrenci2026!` |
| `ekaraca@selcuk.edu.tr` (Ecrin Karaca) | Danışman, 8 öğrencisi var | `Danisman2026!` |
| `oekinci@selcuk.edu.tr` (Onur Ekinci) | Danışman ve bölüm başkanı. Danışman görünümünde açılır; sol alttan "Bölüm başkanı görünümüne geç" | `Kestane73-` |

**Hızlı giriş:** Geliştirme sürümünde (web `npm run dev`, mobil Expo) giriş ekranının altında bu üç hesap için tek tıkla giriş düğmeleri vardır (`web/src/lib/demoAccounts.ts`, `mobile/src/lib/demoAccounts.ts`). Üretim derlemesinde görünmez; derlenmiş sürümde göstermek için `VITE_DEMO_LOGIN=true` / `EXPO_PUBLIC_DEMO_LOGIN=true`.

Kaydı silinmiş veya yatay geçişle ayrılmış öğrenci giriş yapamaz.

## Testler

| Bölüm | Komut | Sayı |
| --- | --- | --- |
| Backend birim (iş kuralları) | `cd backend && dotnet test tests/OgrenciDanismanlik.UnitTests` | 566 |
| Backend entegrasyon (API, yetki, okul API'si istemcisi, ilk açılış; Docker'daki SQL Server'da ayrı test veritabanı, okula istek gitmez) | `cd backend && dotnet test tests/OgrenciDanismanlik.IntegrationTests` | 548 |
| Web (Vitest + Testing Library) | `cd web && npm test` · `npm run lint && npm run build` | 262 |
| Mobil (Jest) | `cd mobile && npm test` · `npm run lint && npm run typecheck` | 138 |
| Kabul testi (Senaryo 1–7, `yedek` profiliyle çalışan API'ye karşı) | `python tools/kabul-testi/senaryolar.py` — önce [okuyun](tools/kabul-testi/README.md) | 54 kontrol |

Testlerin gerçekten hata yakaladığı her adımda mutasyonla (koda bilerek hata koyup testin düştüğünü görerek) denendi; sonuçlar `docs/planlar/` altındaki adım planlarında.

## Yapılandırma

Ayarlar `backend/src/OgrenciDanismanlik.Api/appsettings.json` dosyasında; gizli bilgiler user-secrets'ta (üretimde ortam değişkeninde).

| Ayar | Varsayılan | Açıklama |
| --- | --- | --- |
| `Obis:Source` | `Fake` (geliştirmede `Http`) | `Http`: okulun öğrenci API'si; `Fake`: uygulamanın içinde üretilen sahte veri (testler ve `yedek` profili) |
| `Obis:DepartmentCodes` | `["331100"]` (geliştirmede `["033001"]`) | Verisi OBİS'ten çekilecek 6 haneli birim kodları |
| `Database:Name` / `MigrateOnStartup` | yok / `false` (geliştirmede `OgrenciDanismanlik_Okul` / `true`) | Bağlantı dizesindeki veritabanı adının yerine geçer; açılışta veritabanını ve tabloları kurar. Üretimde boş / kapalı |
| `Obis:StaffEmailDomain` / `StudentEmailDomain` | `selcuk.edu.tr` / `ogr.selcuk.edu.tr` | Senkronizasyonda denetlenen e-posta alan adları (öğrenci: `ogrencino@…`) |
| `Obis:Http:BaseUrl` / `ApiKey` / `TimeoutSeconds` | geliştirmede `https://tf.selcuk.edu.tr/testapi` / yok / `30` | OBİS servis adresi; anahtar gizlidir (user-secrets). Bölüm başkanı panelden de değiştirebilir (9.2) |
| `Obis:Http:RequestDelayMilliseconds` | `250` (geliştirmede `300`) | Senkronizasyonda iki istek arasındaki bekleme; okul sunucusunu yormamak için |
| `Obis:SyncOnStartup` | geliştirmede `true` | Öğrenci tablosu boşsa açılışta bir kez senkronizasyon |
| `Obis:NightlySync:Enabled` / `Time` | `true` / `02:00` (geliştirmede kapalı) | Gece senkronizasyon görevi, uygulamanın saat diliminde |
| `Notifications:RetentionDays` | `90` | Okunmuş bildirimlerin silinme süresi |
| `Academic:TimeZoneId` | `Europe/Istanbul` | "Bugün" ve randevu saatlerinin saat dilimi |
| `Documents:StoragePath` | `uploads` | Yüklenen belgelerin klasörü (veritabanında yalnızca meta bilgi) |
| `Email:Enabled` / `Email:Smtp:*` | `false` (geliştirmede `true`, Mailpit `localhost:1025`) | Danışmanın öğrenciye mail göndermesi ve son gün hatırlatması (8.7); SMTP şifresi user-secrets / ortam değişkeninde |
| `Email:TestRedirectTo` | yok | Doluysa OBİS adreslerine (okul / kurumsal) giden mailler bu test kutusuna gider; bilgi formundaki kişisel adresler doğrudan gider (8.8). Gerçek SMTP ile denerken kullanılır, canlıda boş |
| `Email:ReminderDaysBefore` / `ReminderTime` / `RetentionDays` | `2` / `09:00` / `365` | Belge kategorisi hatırlatması kaç gün kala ve saat kaçta; maillerin saklanma süresi |
| `WebAuth:AllowedOrigins` | geliştirmede `http://localhost:5173` | Web isteklerinde kabul edilen Origin'ler |
| `DemoUsers:Enabled` / `AdvisorEmail` / `StudentNumber` | geliştirmede `true` / Ecrin Karaca / Elif Yıldırım | Örnek danışmanlık kayıtlarını (not, randevu, belge, bildirim) oluşturur; hesap açmaz (üretimde kapalı). Kişiler tercihtir, kaynakta yoklarsa uygun başkaları seçilir |
| `Auth:SystemAdminEmails` | boş | Sistem yöneticisi rolü şu an kullanılmıyor; OBİS sayfaları bölüm başkanındadır (K-203) |
| `Obis:Fake:Password` | yok (`yedek` profilinde `Yedek2026!`) | Yalnızca `Obis:Source = Fake` iken herkes için kabul edilen şifre |

### Mailleri gerçek kutulara göndermek (sunum)

Geliştirmede mailler Mailpit'te (http://localhost:8025) kalır. Gerçek kutulara göndermek için bir SMTP hesabı tanımlanır, ör. Gmail (hesapta iki adımlı doğrulama açık olmalı; Google hesabı → Güvenlik → **Uygulama şifreleri** ile 16 haneli şifre alınır). Bilgiler repoya değil user-secrets'a girer (`backend/` içinde):

```bash
dotnet user-secrets set "Email:Smtp:Host" "smtp.gmail.com" --project src/OgrenciDanismanlik.Api
dotnet user-secrets set "Email:Smtp:Port" "587" --project src/OgrenciDanismanlik.Api
dotnet user-secrets set "Email:Smtp:Security" "StartTls" --project src/OgrenciDanismanlik.Api
dotnet user-secrets set "Email:Smtp:UserName" "<gmail adresiniz>" --project src/OgrenciDanismanlik.Api
dotnet user-secrets set "Email:Smtp:Password" "<uygulama şifresi>" --project src/OgrenciDanismanlik.Api
dotnet user-secrets set "Email:FromAddress" "<gmail adresiniz>" --project src/OgrenciDanismanlik.Api
dotnet user-secrets set "Email:TestRedirectTo" "<mailleri görmek istediğiniz kutu>" --project src/OgrenciDanismanlik.Api
```

**Selçuk Üniversitesi okul hesabıyla (Zimbra):** Yukarıdaki komutlarda Gmail yerine okulun SMTP sunucusu yazılır; kullanıcı adı ve gönderen adres okul mail adresiniz, şifre Zimbra şifrenizdir.

| Hesap | `Email:Smtp:Host` | Port / `Security` |
|---|---|---|
| Öğrenci (`…@ogr.selcuk.edu.tr`, webmail `ogrposta.selcuk.edu.tr`) | `ogrposta.selcuk.edu.tr` | `587` / `StartTls` (denendi, çalışıyor) |
| Personel (`…@selcuk.edu.tr`) | `eposta.selcuk.edu.tr` | `587` / `StartTls` (öğrenci hesabı burada girişte reddedilir: `535 authentication failed`) |

- Değerler tırnak içinde, `<…>` olmadan yazılır. Şifrede `$`, `!` gibi karakterler varsa PowerShell'de tek tırnak (`'…'`) kullanın.
- Hangi sunucu olduğunu webmail adresinden anlayabilirsiniz; Zimbra'da SMTP sunucusu genelde webmail'le aynı adrestir.
- Art arda hatalı girişte okul hesabı kilitlenebilir. Gönderilemeyen mail 5 ve 30 dakika sonra kendiliğinden yeniden denenir; ayarı düzeltene kadar API'yi kapatın.

- **`TestRedirectTo` boş bırakılmamalı:** Test verisindeki adresler gerçek alan adındadır (`…@ogr.selcuk.edu.tr`); bu ayar olmadan "Okul maili" seçilince mail gerçek bir kişiye gidebilir. Ayar açıkken okul ve kurumsal adreslere giden mailler bu kutuya `[Test → asıl alıcı]` konusuyla düşer.
- **Kendi adresinize göndermek:** Danışman olarak öğrenci detayında "Mail gönder"e basın, "Adresi elle gir" ile kendi adresinizi yazın; mail yalnızca o adrese gider (test yönlendirmesine takılmaz). Ya da öğrenci olarak bilgi formunda "kişisel e-posta"ya adresinizi yazıp formu gönderin; danışman "Kişisel mail" ya da "İkisi" seçerse mail o adrese gider.
- **Öğrenciden danışmana:** Danışmanın adresi OBİS'ten geldiği için mail test kutusuna düşer.
- Mailpit'e dönmek için: `dotnet user-secrets remove "Email:Smtp:Host"` (ve diğerleri) ya da `dotnet user-secrets clear`.

Sunucuya kurulum için: [`docs/yayina-alma.md`](docs/yayina-alma.md).

## Sorun giderme

- **Veritabanı boş / giriş yapılamıyor:** API ilk açılışta okula ulaşamadıysa veri gelmez; konsolda "OBİS verisi alınamadı" yazar. İnternet bağlantısını kontrol edip API'yi yeniden başlatın.
- **Girişten sonra hep KVKK ekranı:** Yeni veritabanında beklenen davranıştır; metni onaylayın.
- **Web girişte "Sunucuya ulaşılamadı":** Backend 5249 portunda çalışıyor mu? Web, `/api` isteklerini Vite proxy ile oraya yollar.
- **Mobil bağlanamıyor:** Emülatörde `adb reverse tcp:8081 tcp:8081` yapıldı mı; API adresi `10.0.2.2:5249` mü (fiziksel cihazda `EXPO_PUBLIC_API_URL`)?
- **Giriş "Kimlik doğrulama servisine ulaşılamıyor" diyor (503):** Şifreyi okulun test servisi doğrular; internet yok ya da servis kapalı olabilir. Beklemek istemiyorsanız `yedek` profilini kullanın (Kurulum, 3. adım).
- **Giriş "Kurumsal e-posta adresinizle giriş yapın" diyor:** Eski kullanıcı adları (`ayse.kaya`, `220201034`) artık geçmez; e-postanın tamamını yazın.
- **Senkronizasyon "OBİS servisine ulaşılamadı" hatası veriyor:** Okulun servisi kapalı olabilir. Mevcut veri korunur; servis açılınca bölüm başkanı senkronizasyon ekranından "Şimdi çalıştır"a basar.
- **Entegrasyon testleri başlamıyor:** Docker'daki SQL Server çalışıyor olmalı; testler kendi `OgrenciDanismanlik_Test` veritabanlarını kullanır.

## Belgeler

| Belge | İçerik |
| --- | --- |
| [Proje raporu](Ogrenci_Danismanlik_Otomasyonu_Proje_Raporu.md) | Gereksinimler (F1–F14), senaryolar, veritabanı taslağı |
| [`docs/yol-haritasi.md`](docs/yol-haritasi.md) | Aşamalar ve durum |
| [`docs/kararlar.md`](docs/kararlar.md) | Karar kaydı ve sonraki adımlara bırakılanlar |
| [`docs/planlar/`](docs/planlar/) | Her adımın onaylı planı ve doğrulama sonuçları |
| [`docs/senaryolar.md`](docs/senaryolar.md) | Senaryoların uçtan uca denenmesi, ekran görüntüleri |
| [`docs/yayina-alma.md`](docs/yayina-alma.md) | Üretim ortamı notları ve gerçek OBİS'e geçiş |
| [`docs/sunum.md`](docs/sunum.md) | Sunum ve canlı demo akışı |
