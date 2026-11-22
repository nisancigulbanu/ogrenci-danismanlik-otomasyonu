# Öğrenci Danışmanlık Otomasyonu

Akademik danışmanların öğrencilerini takip ettiği; görüşme, randevu ve belge süreçlerini yönettiği web ve mobil uygulama (Selçuk Üniversitesi, bitirme projesi). Ayrıntılı gereksinimler ve senaryolar: [proje raporu](Ogrenci_Danismanlik_Otomasyonu_Proje_Raporu.md).

![Danışman paneli](docs/senaryolar/web-s1-panel-1440.png)

## Neler yapılabiliyor

| Rol | Web | Mobil |
| --- | --- | --- |
| **Öğrenci** | Ana sayfa (danışman, akademik özet, yaklaşan randevu, belge durumu, paylaşılan notlar), randevu talebi ve önerilen saati kabul, belge yükleme ve düzeltilmiş sürüm, bildirimler | Aynı işler |
| **Danışman** | Panel (dikkat gerektiren öğrenciler, bekleyen talepler, yaklaşan randevular, planlanan görüşmeler), öğrenci listesi ve detay (OBİS bilgileri, eksik dersler, uyarılar), görüşme notları, randevu yönetimi ve haftalık müsaitlik, belge inceleme | Panel, öğrenciler, detay, not ekleme/düzenleme, randevular, belgeler, bildirimler |
| **Bölüm yetkilisi** | Bölüm öğrencilerinin temel listesi, danışman atama (toplu, değiştirme, OBİS uyuşmazlığı), uyarı eşikleri, müfredat | — (yönetim yalnızca web) |
| **Sistem yöneticisi** | OBİS senkronizasyonu: durum, gece görevi, "Şimdi çalıştır", çalışma geçmişi, hata bildirimi | — |

Tüm senaryoların uçtan uca denenmesi ve ekran görüntüleri: [`docs/senaryolar.md`](docs/senaryolar.md).

## Temel ilkeler

1. **OBİS salt okunurdur.** Resmi öğrenci verisinin sahibi OBİS'tir; sistem OBİS'e hiçbir zaman yazmaz. OBİS verisi yalnızca gece senkronizasyonuyla yerel veritabanına kopyalanır.
2. **Veri kaynağı soyutlanmıştır.** OBİS erişimi `IObisDataSource` arayüzünün arkasındadır. Bilgi İşlem erişimi henüz olmadığı için gerçekçi **sahte veri** (`FakeObisDataSource`) kullanılır; erişim gelince yalnızca yeni bir implementasyon yazılır.
3. **Yetki sunucuda denetlenir.** "Danışman yalnızca aktif olarak atanmış öğrencilerini görür" gibi kurallar API'de uygulanır; web ve mobil yalnızca arayüzü gizler.
4. **En az yetki ve KVKK.** TC kimlik no, adres, telefon, sağlık bilgisi modelde yoktur. Giriş, öğrenci kaydı görüntüleme ve kayıt değişiklikleri işlem kaydına (audit) yazılır; serbest metinler kayda kopyalanmaz.
5. **Gerçek öğrenci verisi kullanılmaz.** Tüm demo ve test verisi üretilmiştir.

Kararların gerekçeleriyle tam listesi: [`docs/kararlar.md`](docs/kararlar.md) (K-1 … K-106).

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
    OBIS["OBİS<br/>(şimdilik sahte kaynak)"]
    W -- "REST / JSON" --> API
    M -- "REST / JSON" --> API
    API --> APP --> DOM
    INF --> APP
    INF --> DB
    INF --> FS
    INF -- "salt okunur" --> OBIS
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

- .NET 10 SDK ve `dotnet-ef` aracı: `dotnet tool install --global dotnet-ef`
- Node.js 22+
- Docker Desktop (geliştirme veritabanı için)
- Mobil için: Android Studio emülatörü (ör. Pixel, API 34) ve emülatörde **Expo Go**
- İsteğe bağlı: Python 3.10+ (kabul betiği)

## Kurulum (geliştirme)

### 1. Veritabanı

```bash
cp .env.example .env          # şifreyi değiştirin (en az 8 karakter; büyük/küçük harf, rakam, sembol)
docker compose up -d          # SQL Server 1433 portunda
```

Çalıştığını anlamak için: `docker ps` çıktısında `ogrenci-danismanlik-mssql` "healthy" görünmeli.

### 2. Gizli ayarlar (repoya girmez)

```bash
cd backend
dotnet user-secrets set "ConnectionStrings:Default" "Server=localhost,1433;Database=OgrenciDanismanlik;User Id=sa;Password=<.env'deki şifre>;TrustServerCertificate=True" --project src/OgrenciDanismanlik.Api
dotnet user-secrets set "Jwt:SigningKey" "<en az 32 karakterlik rastgele bir metin>" --project src/OgrenciDanismanlik.Api
```

### 3. Tablolar ve backend

```bash
dotnet ef database update --project src/OgrenciDanismanlik.Infrastructure --startup-project src/OgrenciDanismanlik.Api
dotnet run --project src/OgrenciDanismanlik.Api
```

İlk çalıştırmada boş veritabanı sahte OBİS verisiyle doldurulur, demo hesaplar ve demo kayıtlar (not, randevu, belge, bildirim) oluşur. Çalıştığını anlamak için: http://localhost:5249/scalar adresinde API belgesi açılmalı.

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

Tüm demo hesapların şifresi `Demo123!`. Yeni veritabanında ilk girişte KVKK aydınlatma metninin onaylanması istenir.

| Kullanıcı adı | Rol |
| --- | --- |
| `ayse.kaya` | Danışman |
| `220201034` (Mehmet Yılmaz) | Öğrenci; diğer öğrenciler de öğrenci numarasıyla girer |
| `bolum.admin` | Bölüm yetkilisi |
| `sistem.admin` | Sistem yöneticisi |

## Testler

| Bölüm | Komut | Sayı |
| --- | --- | --- |
| Backend birim (iş kuralları) | `cd backend && dotnet test tests/OgrenciDanismanlik.UnitTests` | 248 |
| Backend entegrasyon (API ve yetki; Docker'daki SQL Server'da ayrı test veritabanı) | `cd backend && dotnet test tests/OgrenciDanismanlik.IntegrationTests` | 224 |
| Web (Vitest + Testing Library) | `cd web && npm test` · `npm run lint && npm run build` | 141 |
| Mobil (Jest) | `cd mobile && npm test` · `npm run lint && npm run typecheck` | 90 |
| Kabul testi (Senaryo 1–7, çalışan API'ye karşı) | `python tools/kabul-testi/senaryolar.py` — önce [okuyun](tools/kabul-testi/README.md) | 56 kontrol |

Testlerin gerçekten hata yakaladığı her adımda mutasyonla (koda bilerek hata koyup testin düştüğünü görerek) denendi; sonuçlar `docs/planlar/` altındaki adım planlarında.

## Yapılandırma

Ayarlar `backend/src/OgrenciDanismanlik.Api/appsettings.json` dosyasında; gizli bilgiler user-secrets'ta (üretimde ortam değişkeninde).

| Ayar | Varsayılan | Açıklama |
| --- | --- | --- |
| `Obis:Source` | `Fake` | OBİS veri kaynağı (şimdilik yalnızca sahte) |
| `Obis:SyncOnStartup` | geliştirmede `true` | Öğrenci tablosu boşsa açılışta bir kez senkronizasyon |
| `Obis:NightlySync:Enabled` / `Time` | `true` / `02:00` (geliştirmede kapalı) | Gece senkronizasyon görevi, uygulamanın saat diliminde |
| `Notifications:RetentionDays` | `90` | Okunmuş bildirimlerin silinme süresi |
| `Academic:TimeZoneId` | `Europe/Istanbul` | "Bugün" ve randevu saatlerinin saat dilimi |
| `Documents:StoragePath` | `uploads` | Yüklenen belgelerin klasörü (veritabanında yalnızca meta bilgi) |
| `WebAuth:AllowedOrigins` | geliştirmede `http://localhost:5173` | Web isteklerinde kabul edilen Origin'ler |
| `DemoUsers:Enabled` | geliştirmede `true` | Demo hesap ve kayıtları oluştur (üretimde kapalı) |

Sunucuya kurulum için: [`docs/yayina-alma.md`](docs/yayina-alma.md).

## Sorun giderme

- **"Uygulanmamış migration var" uyarısı / tablolar boş:** `dotnet ef database update …` komutunu çalıştırıp API'yi yeniden başlatın.
- **Girişten sonra hep KVKK ekranı:** Yeni veritabanında beklenen davranıştır; metni onaylayın.
- **Web girişte "Sunucuya ulaşılamadı":** Backend 5249 portunda çalışıyor mu? Web, `/api` isteklerini Vite proxy ile oraya yollar.
- **Mobil bağlanamıyor:** Emülatörde `adb reverse tcp:8081 tcp:8081` yapıldı mı; API adresi `10.0.2.2:5249` mü (fiziksel cihazda `EXPO_PUBLIC_API_URL`)?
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
