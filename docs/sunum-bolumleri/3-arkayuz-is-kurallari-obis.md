# 3. Arka yüz B: API uçları, iş kuralları, OBİS entegrasyonu, testler

## Bir cümlede
REST/JSON API, her modül için bir controller ve bir Application servisi; resmî veri OBİS'ten gece senkronizasyonuyla gelir, tüm iş kuralları birim ve entegrasyon testleriyle korunur.

## Anlatılacaklar
1. **API yapısı** — `backend/src/OgrenciDanismanlik.Api/Controllers/`
   - Modüller: Students, MeetingNotes, Appointments + Availability, Documents + DocumentCategories, Alerts, Notifications, InfoForms + Photos, ScholarshipScoring, DepartmentSettings, AdvisorAssignments, Archive, Emails, Dashboard, AdminSync, Kvkk.
   - Controller ince: isteği alır, Application'daki servise verir. Kural servistedir (`backend/src/OgrenciDanismanlik.Application/<Modül>/`).
   - Listeler sayfalı (`page`, `pageSize`). Örnek akış: `GET /api/students/{id}` → `StudentsController` → `StudentQueryService` → `IStudentAccessPolicy` → EF Core sorgusu → DTO.
2. **Öne çıkan iş kuralları** (her biri "Rules" sınıfında, saf ve test edilebilir)
   - **Randevu** (`Appointments/`): danışmanın haftalık müsaitliği dilimlere bölünür; dolu dilim seçilemez; durumlar Bekliyor → Önerildi/Onaylandı/Reddedildi/İptal. Danışman başka saat önerebilir, öğrenci kabul eder.
   - **Uyarı** (`Alerts/`): GANO, bölüm ayarındaki eşiğin altındaysa uyarı; eşik değişince hemen yeniden değerlendirilir.
   - **Burs puanı** (`Scholarships/`): 100 üzerinden (gelir 40, aile/sosyal 20, barınma 15, kardeş 10, öğrencinin geliri 10, GANO 5) + öncelikli grup ek puanı; katsayılar bölüm ayarından.
   - **Belge** (`Documents/`): yükle → incele → onayla / düzeltme iste; dosya türü içerikten denetlenir, boyut sınırlı.
   - **Görüşme notu** (`MeetingNotes/`): paylaşımlı/özel; öğrenci paylaşılmamış notu göremez.
   - **Bildirim + e-posta** (`Notifications/`, `Emails/`): olaylarda sistem içi bildirim; e-postalar kuyruğa yazılıp arka plan servisiyle gönderilir.
   - **PDF / Excel** (`Infrastructure/Export/`): bilgi formu fakültenin TF-ÖİŞL-13 düzeninde PDF; öğrenci listesi filtreyle aynı satırları Excel'e verir.
3. **OBİS entegrasyonu** (`Application/Obis/`, `Infrastructure/Obis/`)
   - `IObisDataSource` arayüzü; geliştirmede `HttpObisDataSource` **okulun test servisinden** (`https://tf.selcuk.edu.tr/testapi`) HTTP ile veri çeker, testlerde `FakeObisDataSource`. Gerçek servis gelince yalnızca adres/sözleşme değişir.
   - **Senkronizasyon** (`ObisSyncService`): veriyi çek → **doğrula** (`ObisSnapshotValidator`) → ekle/güncelle/pasife al → danışman atamasını OBİS'e göre güncelle (eski atama kapanır, geçmiş korunur) → uyarıları yeniden hesapla. Tümü tek transaction; hata olursa eski veri korunur, bölüm başkanına bildirim gider.
   - Gece otomatik (`ObisNightlySyncService`, arka plan servisi) + bölüm başkanı ekranından "Şimdi çalıştır". Her çalışma `SyncRuns`'a özetlenir.
   - Danışman ataması uygulamada yapılamaz; OBİS kazanır.
4. **Testler** (`backend/tests/`)
   - **Birim (xUnit):** saf kurallar — atama, uyarı, randevu çakışması, burs puanı, bölüm ayarları, belge, bildirim…
   - **Entegrasyon (WebApplicationFactory):** gerçek API + test veritabanı; her rolün yalnızca izinli veriye eriştiği denetlenir.
   - **Kabul testi:** `tools/kabul-testi/senaryolar.py`, rapordaki Senaryo 1–7, 54 kontrol.
   - Mutasyon denemesi: kural bilerek bozulunca testlerin kırıldığı gösterildi.

## Gösterilebilecek kod
- Bir controller + servis çifti (ör. `AppointmentsController.cs` + `Application/Appointments/`), `Infrastructure/Obis/ObisSyncService.cs` (adımlar yorumlarda), bir test (ör. `UnitTests/AppointmentRulesTests.cs`).

## Olası sorular
| Soru | Kısa cevap |
| --- | --- |
| OBİS olmadan nasıl geliştirdiniz? | Önce OBİS'i taklit eden kendi servisimiz, sonra okulun test servisi; gerçek öğrenci verisi hiç kullanılmadı. |
| Senkronizasyon yarıda kalırsa? | Tek transaction; geri alınır, eski veri kalır, yöneticiye bildirim gider. |
| Neden her seferinde OBİS'e sormuyorsunuz? | Hız ve OBİS'e yük; yerel kopya gece güncellenir. |
| İki öğrenci aynı saate randevu alırsa? | Uygulama kontrol eder; yarışta atlansa bile veritabanı benzersiz indeksi ikinciyi reddeder (Veritabanı B). |
