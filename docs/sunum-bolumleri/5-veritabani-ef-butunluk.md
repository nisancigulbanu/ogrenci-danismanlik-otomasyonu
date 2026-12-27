# 5. Veritabanı B: EF Core, migration'lar, bütünlük, transaction, audit

## Bir cümlede
Şema **Code-First** EF Core ile koddan üretilir ve migration'larla sürümlenir; kritik kurallar yalnızca uygulamada değil **veritabanında da** (benzersiz indeks, CHECK kısıtı, eşzamanlılık damgası) korunur.

## Anlatılacaklar
1. **Code-First ve migration**
   - Tablolar C# sınıflarından (`Domain/Entities`) üretilir; ayrıntılar (uzunluk, indeks, kısıt, ilişki) her tablo için ayrı yapılandırma sınıfında: `Infrastructure/Persistence/Configurations/*Configuration.cs`. DbContext: `Infrastructure/Persistence/AppDbContext.cs`.
   - Şema değişikliği = yeni migration (`dotnet ef migrations add <Ad>`), uygulama = `dotnet ef database update`. Projede **31 migration** var (`Persistence/Migrations/`); adları projenin gelişim tarihçesini anlatır (InitialCreate → AddMeetingNotes → AddAppointments → … → RemoveStoredPasswords → RemoveCourseData → AddConsentRecords).
   - Geliştirme veritabanı Docker'da SQL Server (`docker-compose.yml`); bağlantı bilgisi repoya girmez (user-secrets / `.env`).
2. **Veritabanı düzeyinde kurallar (en güçlü kısım)**
   - **Tek aktif danışman:** `UX_AdvisorAssignments_ActivePerStudent`, `StudentId` üzerinde filtreli benzersiz indeks (`WHERE EndDate IS NULL`). → `AdvisorAssignmentConfiguration.cs`
   - **Randevu çakışması:** `UX_Appointments_AdvisorSlot`, (Danışman, Tarih, Başlangıç) benzersiz, yalnızca Bekliyor/Önerildi/Onaylandı durumları için. İki öğrenci aynı anda aynı saati isterse ikincisi veritabanında reddedilir. → `AppointmentConfiguration.cs`
   - **CHECK kısıtları:** bitiş > başlangıç (randevu, müsaitlik), atama bitişi ≥ başlangıç, belge boyutu > 0, belge "Bekliyor" değilse inceleme tarihi dolu, bildirimin tek alıcısı olmalı, burs eşiği 0–100, OBİS bağlantı ayarı tek satır.
   - **Eşzamanlılık:** `Appointments` ve `Documents`'ta `RowVersion`; iki kişi aynı kaydı aynı anda değiştirirse ikincisi hata alır (iyimser kilit).
   - **Silme davranışı:** ilişkilerde `Restrict`; öğrenci silinip notlar sahipsiz kalamaz.
   - **İndeksler:** sık sorgular için (danışmanın aktif öğrencileri, öğrencinin talepleri, okunmamış bildirimler, notlar tarihe göre azalan).
3. **Transaction**
   - OBİS senkronizasyonu tek transaction (`ObisSyncService.cs`): ya hepsi yazılır ya hiçbiri. Atamada sıra önemli: önce eskiler kapatılır, sonra yeniler eklenir; yoksa "tek aktif atama" indeksi ihlal edilir.
4. **Otomatik işlem kaydı (audit)**
   - `Infrastructure/Auditing/AuditSaveChangesInterceptor.cs`: `IAuditedEntity` ile işaretli tablolardaki her ekleme/güncelleme/silme, **aynı kaydetme işleminde** `AuditLogs`'a JSON olarak yazılır (eklemede alanlar, güncellemede eski → yeni).
   - KVKK: `[AuditMasked]` alanların değeri hiç yazılmaz ("(gizli)"); senkronizasyon gibi toplu işler tek tek değil `SyncRuns`'a özet yazar.
5. **Diğer:** tarih/saatler UTC saklanır (DbContext'te dönüştürücü); refresh token'ın yalnızca hash'i saklanır; yüklenen dosyanın diskteki adı benzersiz (`StoredFileName`).

## Gösterilebilecek kod
- `AppointmentConfiguration.cs` ve `AdvisorAssignmentConfiguration.cs` (yorumlarıyla birlikte kısa ve anlaşılır), bir migration dosyası (ör. `20261120195021_AddAppointments.cs`), `AuditSaveChangesInterceptor.cs`.
- Test: `IntegrationTests/AdvisorAssignmentDatabaseTests.cs`, `AuditInterceptorTests.cs`.

## Olası sorular
| Soru | Kısa cevap |
| --- | --- |
| Uygulama zaten kontrol ediyorsa neden veritabanında da? | Yarış durumu (aynı anda iki istek) uygulama kontrolünü atlatabilir; veritabanı son savunma hattı. |
| Code-First mi Database-First mi, neden? | Code-First: şema kodla sürümlenir, migration'larla her ortamda aynı kurulur, git'te izlenir. |
| Audit log neden kullanıcı verisini yazmıyor? | KVKK: değişikliğin olduğu kaydedilir, hassas değeri kopyalanmaz. |
| Migration geri alınabilir mi? | Evet; her migration'ın `Down` metodu var. |
