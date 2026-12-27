# `okul-test-api` dalı: devir notu (yapay zekâ / geliştirici için)

> **Geçmiş kaydı (27 Ara 2026):** Burada anlatılan sahte OBİS servisi (ObisMock) ve kaynak seçici kaldırıldı; güncel durum [10.1](docs/planlar/10.1-tek-kaynak-okul-api.md).

> Bu dosya, bu dalda çalışmaya devam edecek bir yapay zekâ asistanı ya da geliştirici için yazıldı. Dalda ne değiştiğini, neden değiştiğini, hangi sorunlarla karşılaşıldığını ve neyin açık kaldığını anlatır. Ayrıntılı tasarım belgeleri: [`docs/planlar/7.1-okul-test-api.md`](docs/planlar/7.1-okul-test-api.md), [`docs/planlar/7.2-obis-kaynak-secici.md`](docs/planlar/7.2-obis-kaynak-secici.md), [`docs/planlar/7.3-musaitlik-disinda-kalan-randevular.md`](docs/planlar/7.3-musaitlik-disinda-kalan-randevular.md), [`docs/planlar/7.4-gecmis-dilimler-karanlik-mod-logo.md`](docs/planlar/7.4-gecmis-dilimler-karanlik-mod-logo.md), [`docs/planlar/7.5-not-formunda-gecmis-gorusmeler.md`](docs/planlar/7.5-not-formunda-gecmis-gorusmeler.md), [`docs/kararlar.md`](docs/kararlar.md) içinde K-148, K-149 ve K-150. Projenin genel kuralları için önce [`CLAUDE.md`](CLAUDE.md) dosyasını oku.

## Özet

- Okul bir test servisi verdi: **https://tf.selcuk.edu.tr/testapi** (belgesi `/testapi/docs`). FastAPI ile yazılmış; içindeki **tüm veriler kurgusal**.
- Dal beş iş yaptı:
  1. **7.1:** Sahte OBİS servisi (ObisMock) ve uygulamanın OBİS istemcisi bu servisin sözleşmesine çevrildi. Değişiklikten etkilenen web ekranları tarandı, 12 işlevsel kırılma bulundu. Kırılmalar **henüz giderilmedi**.
  2. **7.2:** Geliştirmede giriş ekranına **Sahte OBİS / Okul test API** seçicisi eklendi. Hızlı giriş düğmeleri seçili kaynağın hesaplarıyla doluyor.
  3. **7.3:** Danışman müsaitliğini değiştirince dışarıda kalan randevular artık sessizce kaybolmuyor. Kaydetmeden önce liste gösteriliyor; kayıttan sonra Randevular sayfasında "Yeni saat öner / İptal et" bölümü çıkıyor. Ayrıca gece düşen randevu testi düzeltildi.
  4. **7.4:** Randevu dilim seçicide saati geçen boş dilim yalnızca soluk; randevu alınmış (saati geçmiş olsa da) dilim üstü çizili. Siteye aydınlık / karanlık mod düğmesi eklendi. "ÖD" kutusunun yerine Selçuk Üniversitesi logosu geldi.
  5. **7.5:** Görüşme notu eklerken bu öğrenciyle yapılmış randevular listelenir; tıklayınca tarih, tür ve konu dolar; notu olan görüşme seçilirse o not forma açılır ve güncellenir (yalnız web; saat nota kaydedilmez, şema değişmedi).
- Dal `main` (`9b7d85c`) üzerine açıldı. Commit'ler:
  - `5f76380`: Sahte OBİS servisi okul test servisinin sözleşmesinde (7.1).
  - `97c67a3`: giriş ekranında OBİS kaynağı seçici (7.2).
  - Bu dosyanın commit'i.
- Şema değişikliği ve yeni migration yok, yeni paket eklenmedi.

## ⚠️ Okul servisine istek kuralı

- Okulun test servisine **toplu ya da kontrolsüz istek atma**; IP banı riski var. İstek atmadan önce kullanıcıdan (Hamza) onay al.
- Geliştirme sırasında servise yalnızca 2 istek atıldı (`/testapi/docs` ve `/testapi/openapi.json`). Sözleşme `openapi.json`'dan çıkarıldı.
- Uygulamanın okul servisine istek attığı durumlar:
  - Giriş ekranında "Okul test API" **ilk kez** seçildiğinde (veritabanı boşken) senkronizasyon çalışır: 1 birim personeli isteği + her personel için 1 istek, sıralı, aralarında 300 ms.
  - Her girişte 1 `POST hesap/dogrula` isteği.
  - Sistem yöneticisi ekranında "Senkronizasyonu çalıştır" dendiğinde.
- **Gerçek okul şifresini bu servise gönderme.** Servis kurgusal hesaplarla çalışır.
- Bekleyen fikir: `/testapi/test-verileri` ucuna bir istek atılarak test hesapları görülebilir. Bu istek **onay bekliyor, atılmadı**.

## Okul servisinin sözleşmesi (kısa)

| Uç | Döner |
| --- | --- |
| `GET /birim/{birimkod}/personel` | birim adı, fakülte, personel (sicil, unvan, ad soyad). Kod 6 haneye tamamlanır: `33001` → `033001`. |
| `GET /danisman/{sicil}/ogrenciler` | danışmanın öğrencileri: no, ad soyad, sınıf, GANO, mezun olabilir, öğrenim durumu, uyruk |
| `GET /ogrenci/{ogrenci_no}` | öğrenci + danışman sicili ve adı |
| `GET /birimler`, `GET /health` | birim listesi, servis durumu |
| `POST /hesap/dogrula` | `{eposta, sifre}` → `{eposta, dogrulandi}`. HTTP her zaman 200; pasif hesap `false`. |

- Alan adları Türkçe ve `snake_case`. 404 gövdesi `{"detail": "..."}`, kurala uymayan parametrede 422 döner.
- Öğrenim durumu 4 değerden biridir: `Aktif`, `Mezuniyet Aşamasında`, `Pasif`, `Kayıt Dondurmuş`.
- **Servisin vermedikleri:**
  - e-posta,
  - bölüm başkanı,
  - dönemler ve dönem sonuçları,
  - AKTS,
  - öğretim türü,
  - disiplin cezası, normal süreyi aşma,
  - kayıt tarihi,
  - danışmanlık başlangıç tarihi.

## Değiştirilen yerler

### 7.1: sözleşme uyumu (`5f76380`)

| Dosya | Değişiklik |
| --- | --- |
| `backend/src/OgrenciDanismanlik.Infrastructure/Obis/Http/SelcukTestApi.cs` (yeni) | Ortak kurallar (sahte servis ile uygulama aynı kodu kullanır). Durum metni ↔ `StudentStatus` dönüşümü. Personel e-postası = adın ilk harfi + soyad, ASCII (`Ecrin Karaca` → `ekaraca@selcuk.edu.tr`). Öğrenci e-postası `no@ogr.selcuk.edu.tr`. Ad/soyad son kelimeden bölünür. Birim kodu 6 haneye tamamlanır. Türkçe sıralama. |
| `.../Obis/Http/HttpObisDataSource.cs` (yeniden yazıldı) | Her birim kodu için önce personel çekilir, ardından her personelin öğrencileri. İstekler sıralı gider, aralarında `Obis:Http:RequestDelayMilliseconds` beklenir. Herhangi bir istek başarısızsa senkronizasyon hiç başlamaz. Verilmeyen alanlar: GANO `0` → null, AKTS 0, kayıt tarihi sınıftan tahmin edilir (`EstimateEnrolledOn`), başkan boş, dönemler boş. |
| `.../Obis/Http/HttpObisAuthenticator.cs` | `POST hesap/dogrula`, snake_case JSON. 401/403 ya da ulaşılamazsa "şifre yanlış" denmez, `ObisAuthenticationUnavailableException` fırlatılır. |
| `.../Obis/ObisOptions.cs` | `Http.MaxParallelRequests` kaldırıldı, yerine `Http.RequestDelayMilliseconds` (varsayılan 250) geldi. |
| `.../DependencyInjection.cs` | HttpClient adresi sonda `/` ile kurulur (göreli yollar için). |
| `.../Persistence/Configurations/DepartmentSettingsConfiguration.cs` | Kontrol kısıtı `FormattableString.Invariant` ile yazılır (aşağıda "Sorunlar 1"). |
| `backend/src/OgrenciDanismanlik.ObisMock/*` (yeniden yazıldı) | Sahte servis okulun uçlarını `/testapi` altında birebir sunar: aynı alanlar, aynı sıralama, aynı 404/422 yanıtları. Veri `FakeObisDataSource`'tan okul görünümüne çevrilir (`MockData.TestApiData`): siciller yalnız rakam (`P1001` → `1001`), birim adı "… Bölümü", öğrencisi olmayan 2 araştırma görevlisi eklendi (sicil 1101, 1102), yalnızca danışmanı olan öğrenciler listelenir. Şifreler `ObisMock:PersonnelPassword` ve `ObisMock:StudentPassword`. `ObisMock:ExtraStaffEmails` listesindeki adresler personel şifresiyle girer. İsteğe bağlı `X-Api-Key` desteği var. |
| `backend/src/OgrenciDanismanlik.Api/appsettings*.json` | `RequestDelayMilliseconds`. Development'ta BaseUrl `http://localhost:5250/testapi`. |
| `backend/tests/.../ObisMockTests.cs` (yeniden yazıldı) | 42 test: sözleşme, hata yanıtları, kimlik doğrulama, `HttpObisDataSource` ile uçtan uca senkronizasyon. |
| `README.md`, `docs/planlar/7.1-okul-test-api.md`, `docs/kararlar.md` (K-148), `docs/planlar/README.md` | Belgeler. |

### 7.2: OBİS kaynağı seçici (`97c67a3`)

| Dosya | Değişiklik |
| --- | --- |
| `.../Infrastructure/Obis/ObisSourceSwitch.cs` (yeni) | `ObisSourceSwitchOptions` (`Obis:SourceSwitch`). `IObisSourceSelector` seçili kaynağı bellekte tutar ve bağlantı dizesini o kaynağın veritabanına çevirir (`SqlConnectionStringBuilder.InitialCatalog`). `ObisSourceSwitcher` kaynağı değiştirir, migration'ları uygular, veritabanı boşsa senkronizasyonu bir kez çalıştırır (bildirim üretmez). |
| `.../Infrastructure/DependencyInjection.cs` | `AppDbContext` bağlantısı `selector.ResolveConnectionString(...)` ile kurulur. Selector ve switcher singleton olarak kaydedilir. |
| `HttpObisDataSource.cs`, `HttpObisAuthenticator.cs` | Seçim açıksa istekler seçili kaynağın adresine gider; birim kodu ve bekleme süresi de seçili kaynaktan alınır. Seçim kapalıysa davranış eskisi gibi. |
| `.../Obis/ObisStartupSync.cs` | `PrepareObisSourceOnStartupAsync`: açılışta varsayılan kaynağın veritabanını hazırlar. Hata olursa uygulama yine açılır. |
| `backend/src/OgrenciDanismanlik.Api/Auth/JwtTokenService.cs` | Token `obis_src` claim'i taşır. |
| `backend/src/OgrenciDanismanlik.Api/Program.cs` | `JwtBearerEvents.OnTokenValidated`: token'daki kaynak seçili kaynakla uyuşmazsa token reddedilir (401). Açılışta `PrepareObisSourceOnStartupAsync` çağrılır. |
| `.../Api/Controllers/DevObisSourceController.cs` (yeni) | `GET /api/dev/obis-source` (durum) ve `PUT /api/dev/obis-source` `{source}`. **Anonim**; yalnızca `Development` ortamında ve `Obis:SourceSwitch:Enabled` açıkken vardır, aksi halde 404. |
| `.../Api/appsettings.Development.json` | `Obis:SourceSwitch`: `Mock` (localhost:5250, DB `OgrenciDanismanlik_Mock`, birim 331100, 0 ms) ve `School` (tf.selcuk.edu.tr, DB `OgrenciDanismanlik_OkulTestApi`, birim 033001, 300 ms). Varsayılan `Mock`. |
| `backend/tests/.../ApiFactory.cs` | Testlerde `Obis:SourceSwitch:Enabled=false`. Bu olmadan testler geliştirme ayarındaki veritabanına bağlanabilirdi. |
| `backend/tests/.../DevObisSourceApiTests.cs` (yeni, 4 test) | Kapalıyken 404. Kaynak listesi; bilinmeyen kaynakta 400. Servise ulaşılamazsa geçiş hata mesajıyla 200 döner. Kaynak değişince eski token 401 alır, geri dönünce token yine geçerli olur. Testler dışarıya istek atmaz (ulaşılamayan `127.0.0.1:9` adresi kullanılır). |
| `web/src/api/devObisSource.ts` (yeni) | Uç istemcisi. |
| `web/src/lib/demoAccounts.ts` | Hesaplar kaynağa göre ayrıldı (`demoAccountsBySource`, `demoAccountsFor`); her hesabın kendi şifresi var. `DEMO_PASSWORD` kaldırıldı. |
| `web/src/pages/LoginPage.tsx`, `LoginPage.module.css` | "Hızlı giriş" kutusunda "OBİS kaynağı" radiogroup'u ve durum satırı ("167 aktif öğrenci yüklü." ya da hata). Uç 404 dönerse seçici gizlenir. |
| `web/src/test/utils.tsx`, `web/src/App.test.tsx` | Varsayılan `GET /api/dev/obis-source` → 404. Hızlı giriş testi yeni hesaba güncellendi; seçici testi eklendi. |
| `docs/planlar/7.2-obis-kaynak-secici.md`, K-149, README | Belgeler. |

### 7.3: müsaitlik dışında kalan randevular

| Dosya | Değişiklik |
| --- | --- |
| `backend/src/OgrenciDanismanlik.Application/Appointments/AppointmentRules.cs` | `IsWithinAvailability`. `CanTransition` için `outsideAvailability` parametresi: onaylı randevuya öneri yalnızca müsaitlik dışındaysa. |
| `.../Appointments/AppointmentService.cs` | `GetAvailabilityImpactAsync` (kaydetmeden etki). `OutsideAvailability` görünümü. Onaylı randevuya öneride açıklama zorunlu. İşlem anında müsaitlik dışı denetimi. |
| `.../Appointments/AppointmentModels.cs` | `AvailabilityImpact` kaydı, `AppointmentView.OutsideAvailability`. |
| `backend/src/OgrenciDanismanlik.Api/Controllers/AvailabilityController.cs` | `POST /api/availability/me/impact`. |
| `web/src/pages/appointments/AvailabilityDialog.tsx` | Kaydet → etki kontrolü → gerekirse onay adımı ("Yine de kaydet"). |
| `web/src/pages/appointments/AdvisorAppointmentsPage.tsx` | "Müsait saatlerinizin dışında kalan randevular" bölümü (Yeni saat öner / İptal et). |
| `web/src/pages/appointments/AppointmentDialogs.tsx` | `ProposeDialog` onaylı randevuda "Yeni saat öner" başlığı ve zorunlu açıklama. |
| `web/src/api/*`, `schema.d.ts` | Yeni uç ve tipler (`npm run api:types` ile üretildi). |
| Testler | Birim 2, entegrasyon 4, web 3 yeni test. Gece düşen tarih filtresi testinin verisi düzeltildi. |

### 7.4: geçmiş dilimler, karanlık mod, logo

| Dosya | Değişiklik |
| --- | --- |
| `.../Appointments/AppointmentRules.cs` | `StateOf`: dolu dilim saati geçmiş olsa da `Taken`. |
| `.../Appointments/AppointmentService.cs` | Haftayı atlama denetimi dilimin saatine bakar. |
| `web/src/components/WeekSlotPicker.tsx` + css | `.taken` (üstü çizili) / `.past` (soluk), "Geçti" göstergesi. |
| `web/src/styles/tokens.css` | `:root[data-theme='dark']` renkleri; `--on-primary`, `--primary-soft-hover`; `color-scheme`. |
| `web/src/lib/theme.ts`, `web/public/theme-init.js`, `web/index.html` | Tema seçimi, saklama (`odbs-theme`), sistem ayarı, ilk çizimden önce uygulama. |
| `web/src/components/ThemeToggle.tsx` + css | Düğme: üst bar, giriş ekranı, hesap kurulumu. |
| `web/src/components/Logo.tsx` + css, `web/public/selcuk-logo.png` | Okul logosu (Hamza'nın ODBS projesinden, küçültülmüş). |
| `#fff` kullanan birincil zeminli css'ler | `var(--on-primary)`. |

### 7.5: not formunda geçmiş görüşmeler

| Dosya | Değişiklik |
| --- | --- |
| `web/src/pages/students/MeetingNoteDialog.tsx` + css | "Bu öğrenciyle yapılan görüşmeler" listesi (tamamlandı / sonucu bekleyen), tıklayınca tarih-tür-konu, "Not var" işareti. |
| `web/src/pages/students/MeetingNotesTimeline.tsx` | Yüklü notlar forma iletilir (notu olan görüşme seçilince o not düzenlenir). |

## Hızlı giriş hesapları (kurgusal)

| Kaynak | Rol | E-posta | Şifre | Durum |
| --- | --- | --- | --- | --- |
| Sahte OBİS | Öğrenci | `220201034@ogr.selcuk.edu.tr` | `Ogrenci2026!` | doğrulandı |
| Sahte OBİS | Danışman | `akaya@selcuk.edu.tr` | `Danisman2026!` | doğrulandı |
| Sahte OBİS | Sistem yöneticisi | `sistem.yonetici@selcuk.edu.tr` | `Danisman2026!` | doğrulandı |
| Okul test API | Danışman (sicil 7121) | `ekaraca@selcuk.edu.tr` | `Danisman2026!` | openapi örneğinden; **denenmedi** |
| Okul test API | Öğrenci | `202633001@ogr.selcuk.edu.tr` | `Ogrenci2026!` | openapi örneğinden; **denenmedi**; 033001 biriminde olduğu doğrulanmadı |

- Eski demo hesapları (`ayse.kaya@…`, `furkan.sari2@…`, şifre `Demo123!`) artık yalnızca test fabrikasındaki `Fake` kaynakta geçerli.
- Bölüm başkanı rolüyle girilebilecek bir hesap şu an yok (kırılma 1).

## Karşılaşılan sorunlar ve çözümleri

1. **Türkçe bölge ayarı ve "pending model changes" (çözüldü).**
   - Sorun: `DepartmentSettingsConfiguration` kontrol kısıtını sayıyı bölge ayarına göre yazıyordu. Türkçe Windows'ta `4.00` değeri `4,00` oluyordu.
   - Sonuç: EF modeli migration anlık görüntüsüyle uyuşmuyordu. Veritabanlı **tüm** entegrasyon testleri düşüyordu, `dotnet ef database update` çalışmıyordu. Aynı hata `main`'de de vardı.
   - Çözüm: `FormattableString.Invariant`. İngilizce makinede üretilen SQL aynı kaldığı için migration gerekmedi.
2. **`AlignInfoFormWithFacultyForm` migration'ı yerelde uygulanamadı (yerel çözüm, kod değişmedi).**
   - Sorun: Migration, yeni eklenen bir sütunu aynı SQL batch'i içinde UPDATE ediyor; SQL Server bu batch'i reddediyor.
   - Yerel çözüm: `dotnet ef migrations script` ile betik üretildi, UPDATE'ten ve ilk DECLARE'den önce `GO` eklendi, betik `sqlcmd -b` ile uygulandı.
   - Kalıcı düzeltme (migration'ı bölmek) yapılmadı. Migration değişikliği proje kuralı gereği onay ister.
3. **Gece düşen test (7.3'te düzeltildi).**
   - `AppointmentsApiTests.List_is_filtered_by_date_range_with_correct_total` hafta içi akşamdan önce düşüyordu.
   - İlk teşhis ("UTC gün sınırı, 00–03 arası") **yanlıştı**. Gerçek neden: testteki "gelecek randevu" `Future[0]`'a konuyordu ve bu dilim gün içinde bugüne düşüp tarih aralığına giriyordu.
   - Uygulama doğruydu; yalnızca testin verisi düzeltildi (bugünden sonraki ilk dilim).
4. **Çalışan süreç derlemeyi kilitliyor.** API (5249) ya da ObisMock (5250) çalışırken `dotnet build` dosya kilidi hatası verir. Önce süreçleri durdur.
5. **Commit'e log dosyaları kaçtı (düzeltildi).** Repo kökündeki yerel dosyalar (`api.log`, `obis.log`, `web.log`, `docker-compose.override.yml`) `git add -A` ile commit'e girmişti; commit düzeltilerek çıkarıldı. Bunlar yerel ortama ait. **`git add -A` yerine dosyaları tek tek ekle.**

## Web taramasında bulunan 12 kırılma (henüz düzeltilmedi)

Ayrıntılı tablo `docs/planlar/7.1-okul-test-api.md`'de. Kısaca:

| # | Kırılma | Önerilen çözüm (karar verilmedi) |
| --- | --- | --- |
| 1 | Bölüm başkanı yok; başkan ekranlarına kimse giremiyor | Başkanı ayardan tanımla (ör. `DepartmentHeads`: birim kodu → sicil) |
| 2 | Uyarılar oluşmuyor (dönem yok) | Dönemleri standart akademik takvimden üret |
| 3 | AKTS her yerde 0 / 240 | AKTS alanında "OBİS vermiyor" göster ya da alanı gizle |
| 4 | Dönem ortalamaları boş | Aynı yaklaşım; ayrıca servis boş verdiğinde mevcut dönem sonuçlarını silme |
| 5 | Demo hızlı giriş | **7.2 ile çözüldü** |
| 6 | Demo kayıtlar oluşmuyor (tohumlayıcı `ayse.kaya@` arıyor) | Tohumlayıcıyı e-posta yerine sicille ya da yeni e-postayla eşle |
| 7 | Pasif öğrencinin ataması her senkronizasyonda bir açılıp bir kapanıyor (**senkronizasyon hatası**) | Pasif öğrenciye atama açma; "kaydı bitenin atamasını kapat" adımını buna göre düzelt |
| 8 | Araştırma görevlileri danışman sayılıyor | Yalnızca öğrencisi olan personeli danışman say |
| 9 | Yalnızca 4 durum geliyor; Erasmus, II. öğretim vb. filtreleri boş | Filtrelerde yalnızca veride olan değerleri göster; gerekirse `Passive` durumu ekle (şema değişikliği, onay ister) |
| 10 | Danışmanı olmayan öğrenciler görünmüyor | Servisin sınırı; belgele ya da okula sor |
| 11 | Sistem yöneticisi okul servisinde yok | Öğrencisi olmayan bir test personelini `Auth:SystemAdminEmails`'e ekle (hesabı bulmak için `test-verileri` isteği onay bekliyor) |
| 12 | Kayıt tarihi ve danışmanlık başlangıcı yaklaşık | Tahmini değeri gizle ya da "yaklaşık" diye işaretle |

Önerilen sıra: 7, 6 → 1, 2, 8 → 3, 4, 9, 12 → 10, 11. Hangilerinin yapılacağına kullanıcı karar verecek.

## Yerelde çalıştırma

- **SQL Server:** Docker'da çalışıyor. Bu makinede proje için `nisan-mssql` konteyneri 1434 portunda; port, repoya girmeyen yerel `docker-compose.override.yml` ile ayarlandı. Aynı makinedeki `ogrenci-danismanlik-mssql` (1433) **başka bir projeye ait, dokunma**. Bağlantı dizesi API'nin user-secrets'ında (`ConnectionStrings:Default`).
- **Sıra:**
  1. ObisMock: `cd backend && dotnet run --project src/OgrenciDanismanlik.ObisMock --launch-profile http` (5250; sağlık kontrolü `/testapi/health`).
  2. API: `dotnet run --project src/OgrenciDanismanlik.Api --launch-profile http` (5249). Açılışta `OgrenciDanismanlik_Mock` hazırlanır, boşsa senkronize edilir.
  3. Web: `cd web && npm run dev` (5173). Giriş ekranında OBİS kaynağını seç.
- **Veritabanları:**
  - `OgrenciDanismanlik_Mock` ve `OgrenciDanismanlik_OkulTestApi` kaynak seçicinin veritabanlarıdır. Okul veritabanı ilk "Okul test API" seçiminde oluşur.
  - `OgrenciDanismanlik_TestApi`, 7.1 taramasından kalan geçici veritabanı; silinebilir.
  - Asıl geliştirme veritabanı `OgrenciDanismanlik` bu dalda kullanılmadı.
- **Seçimin ömrü:** Seçim bellekte tutulur; API yeniden başlayınca `Mock`'a döner. Kaynak değişince açık oturumlar kapanır.
- **Okul servisine kalıcı geçiş:** Seçici olmadan geçmek için `Obis:SourceSwitch:Enabled=false` yap ve `Obis:Http:BaseUrl=https://tf.selcuk.edu.tr/testapi`, `Obis:DepartmentCodes=["033001"]` ayarla.

## Test durumu (4 Ara 2026)

| Kontrol | Sonuç |
| --- | --- |
| Backend birim | 348/348 (dilim durumu testine 2 iddia eklendi) |
| Backend entegrasyon | 384/384 |
| Web Vitest | 184/184; `npm run lint` ve `npm run build` temiz |
| Tarayıcı (Playwright) | Sahte OBİS'te 3 hızlı giriş KVKK ekranına geçti. 7.3 akışı uçtan uca denendi. Okul seçeneğini kullanıcı denedi (öğrenci girişi, randevu talebi ve önerisi çalıştı). |
| Mobil | Bu dalda dokunulmadı, testleri çalıştırılmadı. Mobilin demo hesapları (`mobile/src/lib/demoAccounts.ts`) hâlâ eski hesaplar. |

## Açık işler

- [ ] Okul test API seçeneğinin kullanıcı tarafından denenmesi (okul hesaplarının doğrulanması).
- [ ] 12 kırılmadan hangilerinin düzeltileceğine karar verilmesi ve düzeltilmesi.
- [ ] Mobil demo hesaplarının güncellenmesi (mobilde kaynak seçici yok; mobil, sunucuda o an seçili kaynağı kullanır).
- [ ] `AlignInfoFormWithFacultyForm` migration'ının GO sorunu (onay gerekir).
- [ ] Dalın `main`'e birleştirilmesi: proje sahibinin (Gülbanu Nişancı) incelemesine bağlı.
