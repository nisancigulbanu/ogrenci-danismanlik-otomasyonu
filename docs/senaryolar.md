# Kullanıcı senaryolarının uçtan uca denenmesi (4.1)

Rapor Bölüm 7'deki senaryoların gerçekten çalıştığının kaydı. İlk deneme: **22 Kasım 2026**.

> **Güncelleme (27 Aralık 2026):** Mobil uygulama kaldırıldı (K-205). Senaryo 3 web üzerinden, telefon genişliğinde (390 px) yeniden denendi ve kabul betiği güncel sürümde yeniden çalıştırıldı: **54 kontrolün 54'ü başarılı**. Aşağıdaki diğer gözlemler ve ekran görüntüleri 22 Kasım denemesindendir; o günden sonra değişen kurallar (ör. atamaların yalnızca OBİS'ten gelmesi, K-146; senkronizasyonun bölüm başkanına geçmesi, K-203) karar kaydındadır.

## Nasıl denendi
- **Ortam:** Docker'da SQL Server, boş bir deneme veritabanı (`OgrenciDanismanlik_E2E`, deneme sonunda silindi). API, sahte OBİS verisi ve demo hesaplarla açıldı. Gerçek öğrenci verisi kullanılmadı.
- **Hesaplar:** `ayse.kaya` (danışman), `220201034` Mehmet Yılmaz (öğrenci), `bolum.admin` (bölüm yetkilisi), ayrıca başka bir danışman ve başka öğrenciler (yetki sınırları için).
- **İki katman:**
  1. **API betiği:** her senaryo gerçek rol hesaplarıyla, başlangıçtan sona istek istek yürütüldü; yetki sınırları da aynı akış içinde denendi. Sonuç: **57 kontrolün 57'si başarılı**.
  2. **Web:** headless Edge, 1440 px (masaüstü) ve 390 px (telefon) genişlik. 390 px'te hiçbir sayfada yatay taşma yok (`scrollWidth ≤ 390`).
- **Otomatik testler:** her senaryonun kuralları ayrıca xUnit entegrasyon testleriyle korunuyor (aşağıda adları var).

## Özet

| # | Senaryo | Web | Sonuç |
|---|---|---|---|
| 1 | Danışmanın giriş yapması ve öğrencilerini görmesi | ✔ | Başarılı |
| 2 | Danışmanlık görüşmesinin kaydedilmesi | ✔ | Başarılı |
| 3 | Öğrencinin web üzerinden randevu alması | ✔ | Başarılı (27 Aralık 2026) |
| 4 | Öğrencinin belge iletmesi | ✔ | Başarılı |
| 5 | Yöneticinin danışman atamasını yapması | ✔ | Başarılı |
| 6 | Riskli öğrencilerin otomatik tespiti | ✔ | Başarılı |
| 7 | Verilerin Bilgi İşlem'den güncellenmesi | ✔ (sistem yöneticisi) | Başarılı (4.2; kaynak sahte veri) |

---

## Senaryo 1: Danışmanın giriş yapması ve öğrencilerini görmesi

| Adım | Gözlenen |
|---|---|
| Danışman web'den giriş yapar | Rol `Advisor` olarak belirlendi; menü danışman menüsü. |
| Panelde öğrenci sayısı, dikkat gerektirenler, bekleyen talepler, yaklaşan randevular | Panel: 30 öğrenci, 5 dikkat gerektiren, 1 bekleyen talep. Panel sayısı, liste uzunluğuyla aynı. |
| Arama ve filtre | "Yılmaz" / "Mehmet" araması tek öğrenciyi getirdi; "Dikkat" filtresi yalnızca uyarılı 5 öğrenciyi listeledi (panel ile aynı). |
| Yetki sınırı | Başka danışmanın öğrencisinin detayı **403**. Liste yalnızca aktif atanmış öğrencileri içeriyor. |

![Web: danışman paneli](senaryolar/web-s1-panel-1440.png)
![Web: öğrenci listesinde arama](senaryolar/web-s1-ogrenciler-arama-1440.png)

**İlgili testler:** `StudentAccessPolicyTests.Advisor_sees_only_actively_assigned_students`, `StudentsApiTests.Advisor_cannot_open_other_advisors_student_and_unknown_student_is_404`, `AdvisorDashboardApiTests.Counts_only_own_active_students`, `AlertsApiTests.Student_list_shows_attention_status_and_filters_by_it`.

## Senaryo 2: Danışmanlık görüşmesinin kaydedilmesi

| Adım | Gözlenen |
|---|---|
| Öğrenci detayı: OBİS bilgileri ve geçmiş görüşmeler | Üstte gri, kilitli "OBS" alanı (GANO, dersler, devamsızlık, eksik zorunlu dersler), altta görüşme geçmişi. |
| "Not ekle": tarih, tür, konu, özet, karar, paylaşım | Not eklendi (API betiği); GANO uyarısı işaretlendi ve not öğrenciyle paylaşıldı. |
| Takip işareti ve sonraki görüşme tarihi | Takipli not kaydedildi; panelin "Planlanan görüşmeler" kartı en son notu esas alır. |
| Kayıt log'lanır | Her yeni not için `AuditLogs`'ta kayıt var; öğrenci detayını açmak da (`StudentViewed`) log'landı. |
| Paylaşım kuralı | Öğrenci paylaşılan notu görüyor, paylaşılmayanı **görmüyor**; danışmanın not listesine erişimi **403**; başka danışman notu düzenleyemiyor (**403**). İşaretlenen uyarı "görüşüldü" oldu. |

![Web (390 px): öğrenci detayı](senaryolar/web-s2-ogrenci-detay-390.png)

**İlgili testler:** `MeetingNotesApiTests.Student_sees_only_own_shared_notes_without_advisor_internal_fields`, `Other_advisor_cannot_read_write_or_change_notes_and_denial_is_audited`, `AlertsApiTests.Meeting_note_marks_selected_alerts_as_discussed_and_deleting_it_reopens_them`.

## Senaryo 3: Öğrencinin web üzerinden randevu alması

27 Aralık 2026'da Edge'de, telefon genişliğinde (390 px), `yedek` profilinin sahte verisiyle denendi.

| Adım | Gözlenen |
|---|---|
| Öğrenci danışmanını ve iletişim bilgisini görür | Ana sayfada danışman kartı. |
| Haftalık müsait saatten birini seçer, tür ve konuyu girer | 28 Ara 10:20, Online, Akademik durum seçildi; "Talebiniz danışmanınıza iletildi". |
| Danışman talebi görür; onaylar ya da yeni saat önerir | Talep danışmanın "Bekleyen talepler" listesinde göründü; danışman 1 Oca 10:40'ı önerdi. |
| Öğrenci sonucu bildirimlerde görür | "Danışmanınız başka bir saat önerdi · 1 Oca 2027, 10:40" bildirimi ve "Randevu saatiniz değişti" kutusu geldi; öneri kabul edilince talep "Onaylandı" oldu, danışmana "Önerdiğiniz saat kabul edildi" bildirimi gitti. |
| Kurallar | Başka öğrencinin dolu saati istemesi **409**; en fazla 2 açık talep (**400**); kabul betiğiyle denendi. |

![Web (390 px): danışmanın önerdiği yeni saat](senaryolar/web-s3-oneri-390.png)
![Web: danışmanın randevular ekranı](senaryolar/web-s3-randevular-1440.png)
![Web: öğrencinin talepleri (kendi iptal açıklaması "Açıklamanız")](senaryolar/web-s3-randevularim-1440.png)

**İlgili testler:** `AppointmentsApiTests.Propose_moves_slot_and_student_accepts`, `Taken_slot_returns_409`, `Student_can_have_at_most_two_open_requests`, `Other_advisor_cannot_act_on_appointment` (4.1'de eklendi), `NotificationsApiTests.Appointment_flow_notifies_the_other_side`.

## Senaryo 4: Öğrencinin belge iletmesi

| Adım | Gözlenen |
|---|---|
| Belge türünü seçip dosya yükler | PDF yüklendi (201). |
| Sistem tür ve boyutu kontrol eder, danışmana bildirim | `.txt` reddedildi, 11 MB'lık PDF reddedildi; danışmana "Yeni belge" bildirimi. Başka danışman dosyayı açamadı (**403**). |
| Danışman inceler: "incelendi" ya da açıklamalı "düzeltme istendi" | "İmza eksik." notuyla düzeltme istendi; öğrenci düzeltilmiş sürümü bağlı olarak gönderdi; danışman "incelendi" dedi. |
| Öğrenci durumu takip eder | Zincir görünüyor: "Yerine yenisi gönderildi" → "İncelendi"; öğrenciye "Belgeniz incelendi" bildirimi. |

![Web: Belgelerim](senaryolar/web-s4-belgelerim-1440.png)

**İlgili testler:** `DocumentsApiTests.Student_sees_and_downloads_only_own_documents`, `Advisor_sees_only_active_students_documents`, `Only_own_correction_requested_documents_can_be_replaced`.

## Senaryo 5: Yöneticinin danışman atamasını yapması

| Adım | Gözlenen |
|---|---|
| Atama ekranı; danışmanı olmayan öğrenciler | "Atanmamış" filtresi danışmansız öğrencileri listeledi. |
| Toplu seçip atama; danışmanın mevcut öğrenci sayısı | 2 öğrenci toplu atandı; danışmanın öğrenci sayısı 2 arttı; danışmana "Yeni öğrenciler atandı" bildirimi. |
| Danışman değişikliği; eski kayıtlar korunur | Eski atama kapandı, yenisi açıldı. Eski danışmanın notu yeni danışmana "önceki danışman" olarak görünüyor ama düzenlenemiyor; eski danışman artık **403**. Eski danışmanla açık randevu iptal edildi, öğrenciye "Danışmanınız değişti" bildirimi. |

![Web: danışman atama](senaryolar/web-s5-danisman-atama-1440.png)

**İlgili testler:** `AdvisorAssignmentsApiTests` (19 test), `MeetingNotesApiTests.After_reassignment_new_advisor_sees_history_but_only_author_rules_apply`, `AppointmentsApiTests.Reassignment_cancels_open_appointments_with_former_advisor`.

## Senaryo 6: Riskli öğrencilerin otomatik tespiti

| Adım | Gözlenen |
|---|---|
| Veri/eşik değişince kurallar yeniden değerlendirilir | Bölüm yetkilisi GANO eşiğini 3.00'a çıkarınca dikkat gerektiren sayısı arttı (danışmana "Yeni uyarılar" özeti); eşik 2.00'a geri alındı. |
| Uyarı kaydı ve panelde gösterim | Kurala takılan öğrencide açık uyarı oluştu, panelde listelendi. |
| Görüşme yapılınca "görüşüldü" | Uyarı seçilerek yazılan notla "görüşüldü" oldu. Danışman eşikleri değiştiremez (**403**). |

![Web: uyarı eşikleri ve müfredat](senaryolar/web-s6-ayarlar-1440.png)
![Web: bildirim zili](senaryolar/web-bildirim-zili-danisman-1440.png)

**İlgili testler:** `AlertsApiTests.Changing_thresholds_reevaluates_only_own_department`, `Evaluation_creates_alerts_with_default_thresholds_and_is_idempotent`, birim testleri `AlertRulesTests`.

## Senaryo 7: Verilerin Bilgi İşlem'den güncellenmesi
4.2'de denendi (22 Kasım 2026). Bilgi İşlem erişimi henüz olmadığı için kaynak sahte veridir; akışın geri kalanı gerçektir.

| Adım | Gözlenen |
|---|---|
| Belirlenen aralıkla (her gece) çalışır | Gece görevi deneme için birkaç dakika sonrasına (18:13) ayarlandı; tam o anda kendiliğinden çalıştı ("Gece görevi"), sonraki çalışma ertesi güne kaydı. Normal ayar her gece 02:00 (İstanbul). |
| Kayıtlar çekilir, doğrulanır, eklenir/güncellenir | Yazmadan önce doğrulama (zorunlu alan, tekrar eden kayıt, aralık, bilinmeyen referans). Geçersiz veri hiçbir tabloya dokunmaz. |
| "Şimdi çalıştır" (sistem yöneticisi) | 202 ile arka planda başladı; çalışırken ikinci istek **409**. Kayıt "Elle", audit'te `SyncTriggered`. Diğer roller ekrana ve uç noktalara **403**. |
| Hata log'lanır, sistem yöneticisine bildirilir, veri korunur | Kaynak hata verecek şekilde açıldı: çalışma "Başarısız" ve hata mesajıyla kaydedildi; danışmanın öğrenci sayısı değişmedi. Zilde "OBİS senkronizasyonu başarısız · Mevcut veri korundu"; ikinci hata aynı bildirimi "2 çalışma üst üste başarısız" olarak güncelledi. Hata ayrıntısı bildirime girmedi. Danışman, öğrenci ve bölüm yetkilisi bu bildirimi görmedi. |
| Eski bildirimler | Gece görevinden sonra okunmuş ve 90 günü geçmiş bildirimler silinir (okunmamışlar kalır). |

![Web: OBİS senkronizasyonu ekranı](senaryolar/web-s7-senkronizasyon-1440.png)
![Web: sistem yöneticisinin zili](senaryolar/web-s7-bildirim-zili-1440.png)
![Web (390 px): senkronizasyon ekranı](senaryolar/web-s7-senkronizasyon-390.png)

**İlgili testler:** `SyncAdminApiTests` (8 test: yetki, elle çalıştırma ve 409, hata bildirimi ve ardışık sayaç, rol kutusunun gizliliği, 90 gün temizliği), `ObisSyncServiceTests` (10), birim testleri `ObisSnapshotValidatorTests`, `SyncScheduleTests`, `ObisSyncRunnerTests`.

## Denemede bulunup düzeltilenler
- **Demo bildirimleri gerçek kayıtlarla uyuşmuyordu** (öneri bildirimi "27 Kas", randevu 25 Kas). Bildirimler artık demo randevu ve belgelerden üretiliyor (K-98).
- **Web'de öğrencinin kendi iptal açıklaması "Danışman notu" görünüyordu.** Artık "Açıklamanız"; danışman tarafında "Öğrencinin açıklaması" / "Notunuz" (K-97).
- **Bildirim listesi açılınca rozet eski kalıyordu** (liste "Okunmamış (5)", rozet "4"; 60 sn sonra düzeliyordu). Liste her yenilendiğinde rozet de yenileniyor (K-100).
