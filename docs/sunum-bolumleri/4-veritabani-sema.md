# 4. Veritabanı A: Şema, tablolar, ilişkiler

## Bir cümlede
MSSQL üzerinde normalize bir ilişkisel şema; tablolar iki gruba ayrılır: **OBİS'ten gelen salt okunur kopya** ve **projenin kendi danışmanlık verisi**.

## Anlatılacaklar
1. **Neden ilişkisel / MSSQL?** Öğrenci–danışman–görüşme–randevu verisi birbirine bağlı; üniversitenin Microsoft altyapısıyla uyumlu; ASP.NET Core ile doğal çalışır.
2. **Tablo grupları** (entity'ler: `backend/src/OgrenciDanismanlik.Domain/Entities/`)
   - **OBİS kopyası (uygulama düzenlemez, yalnızca senkronizasyon yazar):** `Departments`, `Advisors`, `Students`, `Terms`, `StudentTermResults` (dönem ortalamaları, AKTS), `AdvisorAssignments` (atamalar da OBİS'ten).
   - **Danışmanlık verisi:** `MeetingNotes`, `Appointments`, `AdvisorAvailabilities`, `Documents`, `DocumentCategories`, `Alerts`, `Notifications`, `Emails`.
   - **Öğrenci bilgi formu (KVKK'lı):** `StudentInfoForms`, `StudentScholarships`, `StudentPhotos`.
   - **Ayarlar:** `DepartmentSettings` (GANO eşiği, mezuniyet AKTS), `ScholarshipScoringSettings`, `ObisConnectionSettings` (tek satır).
   - **Sistem / güvenlik:** `AuditLogs`, `ConsentRecords` (KVKK rızası), `SyncRuns` (senkronizasyon geçmişi), Identity tabloları (`AspNetUsers`, roller) + `RefreshTokens`.
3. **Önemli ilişkiler**
   - Department 1–N Student, 1–N Advisor; bölüm başkanı `Departments.HeadAdvisorId` → Advisor.
   - Student N–N Advisor, **`AdvisorAssignments` üzerinden, tarihli**: bir öğrencinin geçmişte çok danışmanı olabilir, aynı anda **tek aktif** ataması (`EndDate IS NULL`).
   - Student 1–N MeetingNote / Appointment / Document / Alert; Student 1–1 StudentInfoForm.
   - Student 1–N StudentTermResult, Term 1–N StudentTermResult.
   - Kullanıcı hesabı (`AppUser`) ya bir öğrenciye ya bir danışmana bağlıdır (`StudentId` / `AdvisorId`, ikisi de benzersiz).
4. **Normalizasyon**
   - Aynı bilgi iki yerde tutulmaz; ekranda birden fazla tablodan bilgi gerekirse sorguda birleştirilir (JOIN), kopyalanmaz.
   - **Tek bilinçli istisna:** OBİS verisinin yerel kopyası (hız, OBİS'e yük binmemesi; gece güncellenir).
5. **Kapsam dışı bırakılanlar:** ders, not, devamsızlık tabloları ilk taslakta vardı; hoca kararıyla kaldırıldı (`RemoveCourseData` migration'ı). Sistem yalnızca toplamları (GANO, AKTS, dönem ortalaması) tutar.
6. **Dosyalar:** belgeler ve fotoğraflar diskte; veritabanında yalnızca meta bilgi (ad, tür, boyut, saklama adı, yükleyen, tarih).

## Gösterilebilecek görseller / kod
- Rapor Bölüm 11'deki ilk şema taslakları ("başlangıçta böyle tasarladık, şimdi böyle" karşılaştırması iyi olur). Not: raporda adı geçen `veritabani_*.png` görselleri depoda yok; elinizdeki rapor kopyasından alın.
- Güncel diyagramı üretmek için SSMS'te "Database Diagram" ya da `AppDbContext` üzerinden bir ER aracı.
- `Domain/Entities/Student.cs`, `AdvisorAssignment.cs`.

## Olası sorular
| Soru | Kısa cevap |
| --- | --- |
| OBİS verisini kopyalamak normalizasyona aykırı değil mi? | Bilinçli istisna; kaynak OBİS, bizdeki salt okunur önbellek, gece güncellenir. |
| Danışman değişirse eski notlar ne olur? | Atama kapanır, yenisi açılır; geçmiş silinmez, notlar öğrenciye bağlı kalır, arşivde görülür. |
| Fotoğraf neden veritabanında değil? | Veritabanını şişirmemek; dosya yetki denetimli uçtan sunulur. |
