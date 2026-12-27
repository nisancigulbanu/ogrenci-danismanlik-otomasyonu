# CLAUDE.md

Öğrenci Danışmanlık Otomasyonu: akademik danışmanların öğrencilerini takip ettiği, görüşme/randevu/belge süreçlerini yönettiği bir sistem (Selçuk Üniversitesi, bitirme/dönem projesi). Ayrıntılı gereksinimler, senaryolar ve veritabanı taslağı için kaynak belge: `Ogrenci_Danismanlik_Otomasyonu_Proje_Raporu.md`. Bir özellik geliştirmeden önce raporun ilgili bölümünü oku (F1–F14 gereksinimleri Bölüm 6, senaryolar Bölüm 7).

> **`okul-test-api` dalı:** Bu dalda çalışıyorsan önce [`OKUL-TEST-API-DALI.md`](OKUL-TEST-API-DALI.md) dosyasını oku (okul test servisine uyum, OBİS kaynağı seçici, bilinen sorunlar, açık işler, istek kuralı).

## Çalışma kuralları (Claude için)

- **Dil:** Bana tüm açıklamaları Türkçe yaz. Kod içi isimler (sınıf, değişken, tablo, endpoint) İngilizce; kod yorumları ve kullanıcıya görünen arayüz metinleri Türkçe.
- **Öğretici ol:** Bu bir öğrenci projesi. Yaptığın değişikliği adım adım ve kısaca açıkla: ne yaptın, neden böyle yaptın, hangi dosyalara dokundun.
- **Test etmeden "tamamlandı" deme:** Yaptığın değişiklikleri mümkün olduğunca test et (build, ilgili testler, gerekiyorsa uygulamayı çalıştırma). Test edemediysen bunu ve nedenini açıkça belirt.
- **Önemli değişikliklerde önce onay al:** Veritabanı şemasını değiştirmeden, migration eklemeden/silmeden, yeni paket eklemeden veya mimariyi önemli ölçüde değiştirmeden önce ne yapacağını anlat ve onayımı bekle.
- **Git:** Commit'i ben yaparım. Kendiliğinden `git commit` / `git push` yapma; istersem commit mesajını Türkçe öner.

## Temel tasarım ilkeleri (bozulmamalı)

1. **OBİS salt okunurdur.** Resmi öğrenci verisinin sahibi OBİS'tir. Sistem OBİS'e hiçbir zaman veri yazmaz. OBİS kaynaklı tablolar (Departments, Students, Advisors, Terms, StudentTermResults) uygulama tarafından düzenlenmez; yalnızca senkronizasyon servisi günceller.
2. **Veri kaynağı soyutlanmıştır.** OBİS erişimi `IObisDataSource` arayüzü (Application) arkasındadır; implementasyonlar Infrastructure'da. Geliştirmede `HttpObisDataSource` okulun test servisinden (`https://tf.selcuk.edu.tr/testapi`) veri çeker; testlerde sahte veri uygulama içinde üretilir (`FakeObisDataSource`). Canlıya geçerken yalnızca adres değişir. **Okulun servisine toplu istek atılmaz:** testler ve denemeler ona bağlanmaz. OBİS verisi veritabanına yalnızca `ObisSyncService` üzerinden girer.
3. **Yetki kontrolü sunucuda yapılır.** "Danışman yalnızca kendisine aktif olarak atanmış öğrencileri görür" gibi kurallar backend'de (Application katmanı / policy) uygulanır; web ve mobil sadece arayüzü gizler, güvenliğe güvenmez.
4. **En az yetki & KVKK.** Öğrenci bilgi formundaki kişisel ve sağlık verileri (TC kimlik no, fotoğraf, adres, telefon, engel, aile ve gelir) yalnızca danışmanlık ve burs değerlendirmesi için, KVKK metnindeki açık rızayla tutulur; form fakültenin basılı formuyla (TF-ÖİŞL-13) aynıdır, PDF çıktısı bu düzende. TC kimlik no Excel'e girmez. Bu verileri yalnızca öğrencinin kendisi, aktif danışmanı ve bölüm başkanı görür (K-125). Kritik işlemler (giriş, öğrenci kaydı görüntüleme, kayıt değişikliği) `AuditLogs` tablosuna yazılır; formun değerleri log'a yazılmaz.
5. **Gerçek öğrenci verisi kullanılmaz.** Geliştirme verisi okulun test servisindeki kurgusal kişilerdir; testlerde ve yedekte `FakeObisDataSource`. Örnek görüşme, randevu ve belgeler `Demo*Seeder`'larda yazılır.
6. **Yönetim ekranları sadece web'de.** Mobil uygulama öğrenci ve danışmanın günlük işlerine (randevu, belge, bildirim, öğrenci detayı) odaklanır.
7. **Normalize şema.** Veri kopyalanmaz; tek bilinçli istisna OBİS verisinin yerel kopyasıdır (gece senkronizasyonu ile güncellenir).
8. **Dosyalar diskte.** Yüklenen belgeler ve fotoğraflar (türü içerikten denetlenir, boyut sınırlı) sunucu dosya sisteminde tutulur; veritabanında yalnızca meta bilgi saklanır. Dosyalar hiçbir zaman statik/herkese açık adresten sunulmaz, yalnızca yetki denetimli uçlardan.

## Roller

`Student`, `Advisor`, `DepartmentAdmin` (bölüm yetkilisi), `SystemAdmin`. Yetki tablosu raporun Bölüm 4'ündedir.

Öğrenci verisine erişim (`IStudentAccessPolicy`; öğrenci verisi sunan her servis bunu kullanır): öğrenci yalnızca kendisi; danışman yalnızca **aktif** atanmış öğrencileri; bölüm yetkilisi (bölüm başkanı) kendi bölümünün tüm öğrencileri için danışmanın gördüğü her şeyi **salt okunur** görür (liste, detay, görüşme notları, danışman geçmişi, uyarılar, randevular, belgeler; yazma işlemleri danışmanda); sistem yöneticisi öğrenci verisi görmez. **Danışman atamaları yalnızca OBİS'ten gelir**; uygulamada hiçbir rol atama yapamaz, bölüm başkanı atamaları salt okunur görür (K-146). Bölüm başkanının yazabildiği tek yer bölüm ayarlarıdır (GANO eşiği, burs puanlaması).

## Teknoloji ve klasör yapısı

Tek repo (monorepo):

```
backend/   ASP.NET Core 10 (LTS) Web API, katmanlı mimari; projeler OgrenciDanismanlik.* önekli
  src/*.Api              Controller'lar, auth yapılandırması, middleware
  src/*.Application      İş kuralları, servisler, DTO'lar, yetki kuralları
  src/*.Domain           Entity'ler ve enum'lar (bağımlılıksız)
  src/*.Infrastructure   EF Core DbContext, migration'lar, IObisDataSource implementasyonları, dosya depolama, senkronizasyon job'ı
  tests/*.UnitTests      xUnit, Application iş kuralları
  tests/*.IntegrationTests  xUnit + WebApplicationFactory, API ve yetki testleri
web/       Vite + React + TypeScript
mobile/    Expo (React Native) + TypeScript
```

- **Katman bağımlılığı:** Api → Application → Domain; Infrastructure → Application/Domain. Domain hiçbir katmana bağımlı değildir.
- **Servisler** Application'da yazılır, veritabanına `IApplicationDbContext`, kullanıcıya `ICurrentUser` ile erişir. Projenin kendi entity'leri `IAuditedEntity` ile işaretlenir (değişiklikler otomatik loglanır). Endpoint'ler varsayılan olarak giriş ister.
- **Veritabanı:** MSSQL, EF Core Code-First. Geliştirmede Docker ile SQL Server (`docker-compose.yml`). Connection string `appsettings.Development.json` / user-secrets'ta; gizli bilgi repoya girmez.
- **Kimlik doğrulama:** Kurumsal e-posta + şifre; şifreyi OBİS doğrular (`IObisAuthenticator`, yalnızca true/false), uygulama **şifre saklamaz**. Hesap ilk girişte açılır; roller her girişte/yenilemede yerel (senkronize) veriden hesaplanır (bölüm başkanı = `Departments.HeadAdvisorId`, sistem yöneticisi = `Auth:SystemAdminEmails`). Token'da tek aktif rol; bölüm başkanı `switch-role` ile görünüm değiştirir. Identity yalnızca hesap, rol ve kilitlenme için; JWT access + refresh token. Web (`X-Auth-Client: web`) refresh token'ı httpOnly/SameSite=Strict cookie'de taşır, access token yalnızca bellekte; mobil gövdede taşır. Web isteklerinde Origin doğrulanır (`WebAuth:AllowedOrigins`). Hesap kurulumu: KVKK onayı (sunucuda zorunlu).
- **API:** REST, JSON. Listeleme endpoint'leri sayfalama (`page`, `pageSize`) destekler.

## Komutlar

> Proje iskeleti oluşturuldukça bu bölümü güncelle.

```bash
# Veritabanı (kök dizinde; şifre .env'de, şablonu .env.example)
docker compose up -d                       # SQL Server'ı ve Mailpit'i başlat (gönderilen mailler: http://localhost:8025)

# Backend (backend/ içinde)
dotnet build
dotnet test
dotnet run --project src/OgrenciDanismanlik.Api      # http://localhost:5249/scalar; ilk açılışta tabloları kurar, okulun test servisinden veri çeker (~8 istek), örnek kayıt ekler
dotnet run --project src/OgrenciDanismanlik.Api --launch-profile yedek   # okul servisi kapalıyken: uygulama içi sahte veri, ayrı veritabanı
dotnet ef migrations add <Ad> --project src/OgrenciDanismanlik.Infrastructure --startup-project src/OgrenciDanismanlik.Api
dotnet ef database update --project src/OgrenciDanismanlik.Infrastructure --startup-project src/OgrenciDanismanlik.Api

# Web (web/ içinde) — backend çalışırken; /api istekleri Vite proxy ile backend'e gider
npm install
npm run dev                                # http://localhost:5173
npm test                                   # Vitest + Testing Library
npm run lint && npm run build              # oxlint + tsc (strict) + vite build
npm run api:types                          # backend API değişince TS tiplerini yeniden üret (src/api/schema.d.ts, elle düzenlenmez)

# Mobil (mobile/ içinde) — emülatörde: adb reverse tcp:8081 tcp:8081, API http://10.0.2.2:5249
npm install
npx expo start --localhost                 # Expo Go'da exp://localhost:8081
npm test                                   # Jest
npm run lint && npm run typecheck          # oxlint + tsc
npm run api:types                          # web'deki openapi-typescript ile src/api/schema.d.ts

# Kabul testi (depo kökünden; API çalışırken, YENİ demo veritabanında — veriyi değiştirir)
python tools/kabul-testi/senaryolar.py    # Senaryo 1–7, 54 kontrol (API `yedek` profiliyle çalışıyor olmalı)
```

## Test beklentileri

- **İş kuralları için birim testi (xUnit):** danışman ataması (OBİS senkronizasyonunda aynı anda tek aktif atama), uyarı kuralı (GANO eşiği), bölüm ayarları, burs puanı, randevu çakışması. Ders listesi, not, devamsızlık ve müfredat kapsam dışıdır (5.9, K-137).
- **Yetki testleri (WebApplicationFactory):** her rol yalnızca izinli veriye erişir; ör. bir danışman başka danışmanın öğrencisini göremez, öğrenci paylaşılmamış görüşme notunu göremez.
- Yeni bir iş kuralı veya endpoint eklerken ilgili testi de ekle.

## Geliştirme sırası (rapor Bölüm 14)

1. İskelet, veritabanı, giriş ve rol/yetki altyapısı, sahte veri; öğrenci listesi ve detay ekranları
2. Görüşme notları, danışman atama, uyarı kuralları, eksik ders takibi, danışman paneli
3. Randevu sistemi, belge yükleme, sistem içi bildirimler; mobil uygulama ekranları
4. Testler ve düzeltmeler, OBİS veri kaynağının bağlanması (erişim alındıysa), dokümantasyon

**Belgeler (sunum için):** yol haritası `docs/yol-haritasi.md`, adım planları `docs/planlar/`, karar kaydı `docs/kararlar.md`. Her adımın sonunda güncellenir: onaylı plan kopyalanır, kararlar eklenir, "Durum" güncellenir. Adım öncesinde okunmaz; gerekirse yalnızca `grep` ile ilgili satıra bakılır.

## Arayüz kuralları

Referans tasarımlar `Danışmanlık Otomasyonu Ekranları-png/` klasöründe (PNG'ler + ayrıntılı HTML). Bir ekranı yapmadan önce ilgili PNG'ye bak; renk ve ölçüleri oradan al. Tasarımlar referanstır, ileride değişebilir.

- OBİS'ten gelen salt okunur veriler gri zeminde, kilit ikonlu "OBS" etiketiyle gösterilir; danışmanlık verileri beyaz kartlarda. Tablolarda OBS ve danışmanlık sütunları ayrı gruplanır.
- Renk ve fontlar koda gömülmez; web'de CSS değişkenleri, mobilde ortak `theme.ts` kullanılır. Font: IBM Plex Sans.
- Turuncu = dikkat/risk (kırmızı kullanılmaz), yeşil = olumlu durum. Renk tek başına anlam taşımaz, rozet metni de olur.
- Arayüz metinleri Türkçe, cümle düzeninde; tarihler `14 Eki 2026` biçiminde.
