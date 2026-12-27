# Karar kaydı

Bu dosya, geliştirme sırasında alınan kararları ve **nedenlerini** tutar. Commit mesajları *ne* yapıldığını söyler; burası *neden öyle yapıldığını* ve hangi seçeneklerin elendiğini anlatır.

- **Kaynak belge:** [Proje raporu](../Ogrenci_Danismanlik_Otomasyonu_Proje_Raporu.md). Her kayıtta raporla ilişkisi belirtilir:
  - **Rapordan:** raporda olan bir kuralın uygulamadaki karşılığı
  - **Raporda yoktu:** raporun açık bıraktığı bir noktaya verilen karar
  - **Rapordan farklı:** raporda veya önceki planda yazandan bilinçli olarak ayrılan karar
- **Yeni karar eklerken:** sıradaki numarayı verin, eski kayıtları silmeyin. Bir karar değişirse eski kayda "→ K-xx ile değişti" notu düşülür.
- K-1–K-21, 20 Kas 2026'da commit geçmişi, yol haritası ve koddan geriye dönük olarak yazıldı.

## Özet

| No | Karar | Adım | Raporla ilişkisi |
| --- | --- | --- | --- |
| K-1 | .NET 10 (LTS) | 0 | Rapordan farklı (plan .NET 8 diyordu) |
| K-2 | OBİS erişimi bir arayüzün arkasında, şimdilik sahte veri | 1.3 | Rapordan |
| K-3 | OBİS verisinin yerel kopyası: tek transaction, silme yerine pasife alma | 1.3 | Rapordan |
| K-4 | Tek aktif danışman kuralını veritabanı da korur | 1.2 | Rapordan |
| K-5 | Giriş: kullanıcı adı/şifre + JWT; SSO sonraya | 1.4 | Rapordan |
| K-6 | Web'de refresh token httpOnly cookie'de | 1.7 | Raporda yoktu |
| K-7 | Hesap kurulum sırası: önce şifre, sonra KVKK onayı | 1.4 | Raporda yoktu |
| K-8 | Şifre sıfırlamayı yönetici yapar | 1.4 | Raporda yoktu |
| K-9 | Rol bazlı öğrenci erişimi tek bir politikada | 1.5 | Rapordan |
| K-10 | Bölüm yetkilisi GANO göremez, GANO ile filtreleyemez de | 1.6 | Raporda yoktu |
| K-11 | Otomatik audit log, serbest metinler maskeli | 1.5 | Rapordan |
| K-12 | KVKK: hassas kişisel alanlar modelde yok | 1.2 | Rapordan |
| K-13 | Türkçe arama ve sıralama | 1.6 | Raporda yoktu |
| K-14 | Web teknolojileri ve API tiplerinin üretilmesi | 1.7 | Rapordan |
| K-15 | Mesajlaşma askıda | Plan | Rapordan farklı |
| K-16 | Tasarımdan bilinçli farklar | 1.8 | Rapordan farklı |
| K-17 | Görüşme konusu sabit kategori listesi | 2.1 | Raporda yoktu |
| K-18 | Notu yalnızca yazan ve hâlâ aktif danışman düzenler | 2.1 | Raporda yoktu |
| K-19 | Not silme yalnızca ilk 24 saat | 2.1 | Raporda yoktu |
| K-20 | Öğrenci yalnızca paylaşılan notları görür, takip bilgisini görmez | 2.1 | Rapordan |
| K-21 | Görüşme tarihi ileri olamaz, en fazla 1 yıl geri | 2.1 | Raporda yoktu |
| K-22 | Elle yapılan atama OBİS senkronizasyonunda korunur (**geçersiz, K-146**) | 2.2 | Raporda yoktu |
| K-23 | Toplu atama: hepsi ya da hiçbiri (**geçersiz, K-146**) | 2.2 | Raporda yoktu |
| K-24 | Atama geçmişini yalnızca bölüm yetkilisi görür | 2.2 | Raporda yoktu |
| K-25 | Kime atama yapılabilir (**geçersiz, K-146**) | 2.2 | Raporda yoktu |
| K-26 | Tekli ve toplu atama aynı işlem (**geçersiz, K-146**) | 2.2 | Rapordan |
| K-27 | Sahte veride danışmansız yeni öğrenciler | 2.2 | Rapordan |
| K-28 | Uyarı eşikleri bölüm bazında, yönetici ayarından | 2.3 | Rapordan |
| K-29 | Ders tekrarı uyarısı varsayılan olarak 3. alışta | 2.3 | Raporda yoktu |
| K-30 | Devamsızlık kuralı hafta cinsinden: sınıra ≤ 1 hafta | 2.3 | Rapordan |
| K-31 | Elle takip = en son notun takip işareti | 2.3 | Raporda yoktu |
| K-32 | "Görüşüldü" not penceresinden, nota bağlı | 2.3 | Raporda yoktu |
| K-33 | Uyarılar kayıtlı, değerleri sorguda okunur; yaşam döngüsü | 2.3 | Rapordan |
| K-34 | Uyarıları yalnızca danışman görür | 2.3 | Raporda yoktu |
| K-35 | Müfredat ayrı tabloda; öğrencinin müfredatı tek noktada seçilir | 2.4 | Rapordan |
| K-36 | Eksik ders karşılaştırması ders koduna göre, tek noktada | 2.4 | Raporda yoktu |
| K-37 | "Bu dönem açılan ders" = dönemde kaydı olan ders | 2.4 | Raporda yoktu |
| K-38 | Eksik ders uyarısı: geride kalmış, açık ve alınmayan zorunlu dersler | 2.4 | Raporda yoktu |
| K-39 | Yaz döneminde eksik ders uyarısı değerlendirilmez | 2.4 | Raporda yoktu |
| K-40 | Müfredat ekrandan, OBİS kataloğundan seçilerek girilir | 2.4 | Rapordan |
| K-41 | Eksikleri danışman ve öğrenci görür; yalnızca zorunlu dersler | 2.4 | Rapordan |
| K-42 | Sahte veride kaldığı dersi tekrar almayan öğrenci grubu | 2.4 | Raporda yoktu |
| K-43 | Panelde randevu ve mesaj yerine şimdilik takip verisi | 2.5 | Rapordan farklı |
| K-44 | Dikkat listesi: görüşülmemiş uyarı sayısı, son görüşme, ad sırası | 2.5 | Raporda yoktu |
| K-45 | Satırda tek ana rozet + "+N"; görüşülmüş uyarı nötr renkte | 2.5 | Raporda yoktu |
| K-46 | "Dikkat" tanımı tek noktada (StudentAttention) | 2.5 | Raporda yoktu |
| K-47 | Panel yalnızca aktif öğrencileri sayar, audit log'a yazılmaz | 2.5 | Raporda yoktu |
| K-48 | Müsaitlik haftalık tekrarlayan aralıklar; hafta içi 08–20, 28 günlük ufuk | 3.1 | Rapordan |
| K-49 | Sabit 20 dk dilim ızgarası; çakışmanın son garantisi unique index | 3.1 | Raporda yoktu |
| K-50 | Öğrenci başına en fazla 2 açık talep | 3.1 | Raporda yoktu |
| K-51 | "Başka saat öner" öğrencinin kabulüyle kesinleşir | 3.1 | Raporda yoktu |
| K-52 | Saati geçen randevunun durumu hesaplanır; sonuç ancak başladıktan sonra işaretlenir | 3.1 | Raporda yoktu |
| K-53 | Tek saat noktası (IAppClock, Europe/Istanbul); randevu saati duvar saati | 3.1 | Raporda yoktu |
| K-54 | Randevu erişimi: öğrenci aktif danışmanından, danışman yalnız aktif öğrencilerinin | 3.1 | Rapordan |
| K-55 | Danışman değişince açık randevular sistemce iptal edilir | 3.1 | Raporda yoktu |
| K-56 | Panelde randevu KPI'sı ve kartları; takip verisi sol sütunda kalır | 3.1 | Rapordan farklı |
| K-57 | Tamamlanan randevudan görüşme notu formu dolu açılır (şema bağı yok) | 3.1 | Raporda yoktu |
| K-58 | Belge türleri sabit; "Diğer" için açıklama zorunlu | 3.2 | Raporda yoktu |
| K-59 | Dosya türü imzadan denetlenir; diskte GUID adla saklanır | 3.2 | Rapordan |
| K-60 | Düzeltilmiş sürüm önceki belgeye bağlanır | 3.2 | Raporda yoktu |
| K-61 | Öğrenci yalnızca incelenmemiş belgesini geri çeker | 3.2 | Raporda yoktu |
| K-62 | Belge erişimi: öğrenci kendisi, aktif danışman tüm geçmiş | 3.2 | Rapordan |
| K-63 | İndirme yetkili istekle; görüntüleme audit log'a yazılır | 3.2 | Raporda yoktu |
| K-64 | Öğrenci başına en fazla 10 bekleyen belge | 3.2 | Raporda yoktu |
| K-65 | Bildirimler periyodik sorguyla; zil, /bildirimler ve menü rozetleri | 3.3 | Raporda yoktu |
| K-66 | Alıcı kişidir (öğrenci/danışman), kullanıcı hesabı değil | 3.3 | Raporda yoktu |
| K-67 | Bildirim işlemle aynı kayıtta üretilir; metin anlık saklanır | 3.3 | Raporda yoktu |
| K-68 | Serbest açıklamalar bildirime kopyalanmaz | 3.3 | Raporda yoktu |
| K-69 | Uyarı ve atama bildirimleri danışmana gün içi özet | 3.3 | Rapordan |
| K-70 | Eski danışman, öğrencinin bildirimlerini artık görmez | 3.3 | Raporda yoktu |
| K-71 | Bildirimler audit log'a yazılmaz | 3.3 | Raporda yoktu |
| K-72 | Öğrenci ana sayfası tek özet uç noktasından | 3.4 | Rapordan |
| K-73 | Öğrenciye GANO nötr; yalnızca devamsızlık sınıra yakınsa vurgulanır | 3.4 | Raporda yoktu |
| K-74 | Öğrencinin not listesi ayrı uç nokta ve ayrı tip; tam liste yalnızca danışmana | 3.4 | Raporda yoktu |
| K-75 | Ana sayfada öneri kabul edilir; ret ve iptal Randevularım'da | 3.4 | Raporda yoktu |
| K-76 | Öğrenci detayında randevular kartı | 3.4 | Rapordan |

---

## Aşama 0–1: Altyapı, giriş, öğrenci listesi

### K-1 · .NET 10 (LTS)
- **Durum:** Rapordan farklı. Rapor yalnızca "ASP.NET Core" diyor (Bölüm 10); ilk yol haritası .NET 8'i öngörüyordu.
- **Karar:** Backend .NET 10 ile yazıldı.
- **Neden:** .NET 10 güncel uzun destekli (LTS) sürüm; .NET 8'in desteği daha önce bitiyor. Bitirme projesi teslim edildikten sonra da desteklenen bir sürümde kalması tercih edildi.

### K-2 · OBİS erişimi bir arayüzün arkasında, şimdilik sahte veri
- **Durum:** Rapordan (Bölüm 8.3, 8.7).
- **Karar:** Öğrenci verisi `IObisDataSource` arayüzünden okunur. Şu an `FakeObisDataSource` gerçekçi sahte veri üretir: müfredat, not geçmişi, riskli öğrenciler, mezunlar.
- **Neden:** Bilgi İşlem'in hangi yöntemle erişim vereceği belli değil (web servis, veritabanı görünümü, dosya). Erişim gelince yalnızca yeni bir sınıf yazılır, uygulamanın geri kalanı değişmez. Gerçek öğrenci verisi kullanılmaz.
- **Nerede:** `Application/Obis/IObisDataSource.cs`, `Infrastructure/Obis/Fake/`

### K-3 · OBİS verisinin yerel kopyası
- **Durum:** Rapordan (Bölüm 8.6, 11; Senaryo 7).
- **Karar:**
  - OBİS verisi `ObisSyncService` ile yerel veritabanına kopyalanır.
  - Senkronizasyonun tamamı tek transaction'dır; hata olursa hiçbir değişiklik kalmaz.
  - OBİS'ten artık gelmeyen öğrenci ve danışmanlar silinmez, pasife alınır.
  - Her çalışma `SyncRuns` tablosuna özet olarak yazılır.
- **Neden:**
  - Her ekranda OBİS'e gitmek yavaş olur ve OBİS'e yük bindirir. Bu, şemadaki tek bilinçli veri kopyasıdır (Bölüm 11).
  - Yarım kalan bir senkronizasyon veriyi tutarsız bırakmamalı.
  - Pasife alınan öğrencinin görüşme notları gibi bağlı kayıtları korunmalı.
- **Nerede:** `Infrastructure/Obis/ObisSyncService.cs`

### K-4 · Tek aktif danışman kuralını veritabanı da korur
- **Durum:** Rapordan (Bölüm 11: "aynı anda yalnızca bir aktif ataması olur").
- **Karar:**
  - Atamalar silinmez. Danışman değişince eski kaydın `EndDate` alanı doldurulur.
  - Veritabanındaki koşullu benzersiz index (`EndDate IS NULL` olanlarda öğrenci başına tek kayıt) kuralı korur.
- **Neden:** Kural yalnızca uygulama kodunda olsaydı, bir hata veya aynı anda yapılan iki işlem bir öğrenciye iki aktif danışman verebilirdi. Index bunu imkânsız kılar. Geçmiş de korunur (F11: "değişiklik geçmişi tutulmalıdır").
- **Nerede:** `AdvisorAssignmentConfiguration.cs` (`UX_AdvisorAssignments_ActivePerStudent`)

### K-5 · Giriş: kullanıcı adı/şifre + JWT; SSO sonraya (→ K-116 ile değişti)
- **Durum:** Rapordan (F1).
- **Karar:**
  - ASP.NET Core Identity ile şifreler hash'lenerek saklanır.
  - Access token 15 dakika, refresh token 7 gün geçerlidir. Refresh token her kullanımda yenilenir; eski token tekrar kullanılırsa bu durum loglanır.
  - Şifre en az 8 karakter olmalı ve rakam içermelidir.
  - 5 hatalı denemeden sonra hesap 15 dakika kilitlenir.
  - Kurumsal giriş (SSO) Bilgi İşlem bilgisi gelince eklenecek; giriş ekranında butonu pasif durur.
- **Neden:** Web ve mobil aynı hesabı kullanmalı (F1). JWT her iki istemcide de çalışır. Kısa ömürlü access token, çalınırsa verebileceği zararı sınırlar.

### K-6 · Web'de refresh token httpOnly cookie'de
- **Durum:** Raporda yoktu. İlk sürümde token yanıt gövdesinde dönüyordu; 1.7'de değiştirildi.
- **Karar:**
  - Web istemcisi (`X-Auth-Client: web`) refresh token'ı httpOnly, SameSite=Strict bir cookie'de taşır.
  - Access token yalnızca bellekte tutulur.
  - Web'den gelen her veri değiştiren istekte Origin başlığı doğrulanır.
  - Mobil uygulama (3.5) token'ı yanıt gövdesinde alacak.
- **Neden:**
  - httpOnly cookie'yi JavaScript okuyamaz. Sayfaya zararlı kod sızsa bile uzun ömürlü token çalınamaz.
  - SameSite=Strict ve Origin kontrolü, başka sitelerden sahte istek gönderilmesini (CSRF) engeller.
  - Mobilde tarayıcı cookie'si yoktur; token orada cihazın güvenli deposunda tutulacak.

### K-7 · Hesap kurulum sırası: önce şifre, sonra KVKK onayı (→ K-116 ile değişti: şifre adımı yok)
- **Durum:** Raporda yoktu (KVKK aydınlatması yol haritasında eklendi).
- **Karar:**
  - Yönetici tarafından açılan hesap, ilk girişte önce geçici şifreyi değiştirir, sonra KVKK aydınlatma metnini onaylar.
  - Bu sıra sunucuda zorunludur: sıra tamamlanmadan diğer endpoint'ler kullanılamaz.
  - Metin sürümlüdür; metin değişirse onay yeniden istenir.
- **Neden:** Sıra yalnızca arayüzde olsaydı API'ye doğrudan istek atan biri onu atlayabilirdi. KVKK onayının hangi metin sürümüne verildiği kayıt altında olmalı.

### K-8 · Şifre sıfırlamayı yönetici yapar
- **Durum:** Raporda yoktu.
- **Karar:** Şifre sıfırlama, bölüm yetkilisi veya sistem yöneticisi tarafından geçici şifreyle yapılır. E-postayla sıfırlama eklenmedi.
- **Neden:** Kurumsal e-posta (Zimbra, rapor Bölüm 2) üzerinden e-posta göndermek için Bilgi İşlem erişimi gerekiyor. Erişim gelirse e-postayla sıfırlama eklenebilir.

### K-9 · Rol bazlı öğrenci erişimi tek bir politikada
- **Durum:** Rapordan (Bölüm 4, en az yetki ilkesi).
- **Karar:** Öğrenci verisi sunan her servis `IStudentAccessPolicy`'yi kullanır:
  - **Öğrenci:** yalnızca kendisini görür.
  - **Danışman:** yalnızca kendisine **aktif** olarak atanmış öğrencileri görür. Danışman değişince erişim otomatik olarak yeni danışmana geçer.
  - **Bölüm yetkilisi:** kendi bölümünün temel listesini görür; öğrenci detayına erişemez.
  - **Sistem yöneticisi:** öğrenci verisi görmez.
  - Reddedilen erişim denemeleri loglanır.
- **Neden:** Kural tek yerde olunca bir ekranda unutulamaz. Kontrol sunucuda yapılır; arayüz yalnızca düğmeleri gizler.
- **Nerede:** `Application/Students/StudentAccessPolicy.cs`

### K-10 · Bölüm yetkilisi GANO göremez, GANO ile filtreleyemez de
- **Durum:** Raporda yoktu. Rapor yetkiliye "atamaları yönetme" görevi veriyor, akademik veri görme yetkisi vermiyor.
- **Karar:** Bölüm yetkilisinin listesinde GANO, AKTS ve son görüşme alanları boş döner. GANO aralığıyla filtreleme veya sıralama isteği 403 alır.
- **Neden:** GANO'ya göre filtreleme serbest olsaydı, alan gizlense bile "2.00 altı" filtresiyle kimin düşük ortalamalı olduğu dolaylı yoldan öğrenilebilirdi.

### K-11 · Otomatik audit log, serbest metinler maskeli
- **Durum:** Rapordan (F14).
- **Karar:**
  - Projenin kendi tabloları `IAuditedEntity` ile işaretlenir; ekleme, güncelleme ve silme işlemleri otomatik loglanır.
  - Serbest metin alanlarının (görüşme özeti, atama notu) değeri loga yazılmaz (`[AuditMasked]`).
  - Öğrenci görüntülemeleri `StudentViewed` olarak loglanır.
  - Toplu senkronizasyon kayıt kayıt loglanmaz; `SyncRuns` tablosuna özet yazılır.
- **Neden:**
  - Loga yazmayı her servise bırakmak, unutulmaya açıktır.
  - Görüşme notları kişisel bilgi içerebilir; log tablosu bu bilgiyi kopyalayan ikinci bir yer olmamalı (KVKK).
  - Binlerce satırlık senkronizasyonu tek tek loglamak, log tablosunu anlamsız hâle getirir.

### K-12 · KVKK: hassas kişisel alanlar modelde yok
- **Durum:** Rapordan.
- **Karar:** TC kimlik no, telefon, adres ve sağlık bilgisi gibi alanlar hiçbir tabloda yok. Geliştirme ve test verisi her zaman sahte üretilir.
- **Neden:** Danışmanlık için gerekmeyen veri hiç tutulmazsa, sızma riski de olmaz (veri minimizasyonu).

### K-13 · Türkçe arama ve sıralama
- **Durum:** Raporda yoktu.
- **Karar:** Ad ve soyad araması ile sıralaması veritabanında `Turkish_CI_AS` kuralıyla yapılır.
- **Neden:** Varsayılan kuralda "ışık" araması "IŞIK" ile eşleşmez; Ç, Ş, Ü gibi harfler de alfabenin sonuna sıralanır.

### K-14 · Web teknolojileri ve API tiplerinin üretilmesi
- **Durum:** Rapordan (Bölüm 10: React). Ayrıntılar raporda yok.
- **Karar:**
  - Vite + React 19 + TypeScript (strict), TanStack Query, CSS Modules.
  - Renk ve ölçüler `tokens.css` değişkenlerinde, font IBM Plex Sans.
  - TypeScript tipleri backend'in OpenAPI tanımından üretilir (`npm run api:types`); elle yazılmaz.
  - Liste filtreleri adres çubuğunda tutulur.
- **Neden:**
  - Üretilen tipler sayesinde backend'de bir alan değişince web derlenmez. Hata çalışma anında değil, derleme anında yakalanır.
  - Adres çubuğundaki filtreler sayesinde detaydan geri dönünce filtreler kaybolmaz ve bağlantı paylaşılabilir.

### K-15 · Mesajlaşma askıda
- **Durum:** Rapordan farklı. Tasarımlarda "Mesajlar" menüsü var.
- **Karar:** Mesajlaşma şimdilik yapılmıyor ve menüde gösterilmiyor. Zaman kalırsa en sonda eklenecek.
- **Neden:** Rapordaki zorunlu gereksinimler (F1–F14) arasında mesajlaşma yok. Görüşme notları ve randevu sistemi danışman-öğrenci iletişiminin asıl ihtiyacını karşılıyor. Süre zorunlu özelliklere ayrıldı.

### K-16 · Tasarımdan bilinçli farklar
- **Durum:** Rapordan farklı (tasarım PNG'lerine göre).
- **Karar:**
  - Öğrenci listesindeki "Durum" sütunu 2.3'te (uyarı kuralları) eklenecek.
  - "Mesaj gönder" ve "Excel'e aktar" düğmeleri ile Raporlar ekranı yok.
  - "Randevu ver" düğmesi 3.1'de eklenecek.
  - GANO risk eşiği (2.00) şimdilik sabit; 2.3'te yönetici ayarından gelecek. → K-28 ile değişti (2.3).
  - "Durum" sütunu 2.3'te eklendi (K-33).
- **Neden:** Bir düğme, arkasındaki özellik hazır olduğunda eklenir. Çalışmayan düğme gösterilmez.

## Aşama 2.1: Görüşme notları

### K-17 · Görüşme konusu sabit kategori listesi
- **Durum:** Raporda yoktu. F6 "konu" diyor ama biçimini belirtmiyor.
- **Karar:**
  - Konu serbest metin değil, sabit bir listedir: akademik durum, ders seçimi, staj, kariyer, kişisel/motivasyon, diğer.
  - Görüşme türü de üç seçenekten biridir: yüz yüze, online, telefon.
- **Neden:** Sabit kategoriler arayüzde rozet olarak gösterilebilir ve ileride raporlamada sayılabilir ("bu dönem kaç staj görüşmesi yapıldı"). Serbest metin bunu imkânsız kılar.

### K-18 · Notu yalnızca yazan ve hâlâ aktif danışman düzenler
- **Durum:** Raporda yoktu. Senaryo 5'teki "eski kayıtlar yeni danışmana görünür biçimde korunur" ifadesinin uygulaması.
- **Karar:**
  - Her notun yazarı (danışman) kalıcı olarak saklanır.
  - Yeni danışman, önceki danışmanın notlarını görür ama düzenleyemez.
  - Eski danışman öğrenciye erişimini kaybettiği için kendi notunu da artık değiştiremez.
- **Neden:** Bir görüşmenin kaydını yalnızca o görüşmeyi yapan kişi değiştirebilmeli. Danışmanlık bittikten sonra kayıt da sabitlenmeli.

### K-19 · Not silme yalnızca ilk 24 saat
- **Durum:** Raporda yoktu (F6 yalnızca "ekleme ve düzenleme" diyor).
- **Karar:** Danışman kendi notunu yalnızca oluşturduktan sonraki 24 saat içinde silebilir. Sonrasında yalnızca düzenleyebilir. Silme audit log'a yazılır.
- **Neden:** Yanlış öğrenciye yazılan bir not hemen silinebilmeli. Ama danışmanlık geçmişi sonradan sessizce yok edilememeli.

### K-20 · Öğrenci yalnızca paylaşılan notları görür, takip bilgisini görmez
- **Durum:** Rapordan (F6: "öğrenciyle paylaşılıp paylaşılmayacağını belirleyebilmeli").
- **Karar:** Öğrenci yalnızca "öğrenciyle paylaş" işaretli notları görür. Danışmanın takip işareti ve sonraki görüşme tarihi öğrenciden gizlenir.
- **Neden:** Takip işareti danışmanın kendi çalışma notudur ("bu öğrenciyi izle"). Öğrenciye gösterilmesi gereksiz kaygı yaratabilir.

### K-21 · Görüşme tarihi ileri olamaz, en fazla 1 yıl geri
- **Durum:** Raporda yoktu.
- **Karar:**
  - Görüşme tarihi bugünden ileri olamaz ve en fazla 1 yıl öncesi girilebilir.
  - Sonraki görüşme tarihi, görüşme tarihinden sonra olmalıdır.
  - Eski bir notun tarihi değişmedikçe bu sınır düzenlemeyi engellemez.
- **Neden:** Not, yapılmış bir görüşmenin kaydıdır. Sınırlar yanlış yıl girişini yakalar.

## Aşama 2.2: Danışman atama

### K-22 · Elle yapılan atama OBİS senkronizasyonunda korunur
> **Geçersiz (6.2):** Elle atama kaldırıldı; senkronizasyonda her zaman OBİS kazanır (K-146).

- **Durum:** Raporda yoktu. Senaryo 5 (yöneticinin ataması) ile Senaryo 7 (OBİS'ten güncelleme) çakışıyordu.
- **Değerlendirilen seçenekler:**
  1. OBİS kazanır: elle atama ilk gece senkronizasyonunda geri alınır.
  2. Elle atama kazanır. **(seçildi)**
  3. Elle atama kazanır, ama OBİS'teki danışman sonradan değişirse OBİS uygulanır.
- **Karar:**
  - Aktif ataması bölüm yetkilisince elle yapılmış öğrenciye senkronizasyon dokunmaz.
  - OBİS'teki danışman `Students.ObisAdvisorId` alanında tutulur.
  - Sistemdeki danışman OBİS'tekinden farklıysa öğrenci atama ekranında "OBİS'ten farklı" olarak listelenir.
  - Atlanan her kayıt uygulama loguna öğrenci, sistemdeki danışman ve OBİS'teki danışman Id'leriyle yazılır.
  - Farklılığı ayrı bir çakışma tablosunda, her senkronizasyon çalışmasına bağlı olarak tutmak da konuşuldu. Daha basit olduğu için tek sütun tercih edildi; bunun bedeli, çakışmaların çalışma bazında geçmişinin veritabanında tutulmaması.
- **Neden:** Rapora göre atamayı yönetmek yöneticinin işi (Bölüm 4, F11). Yöneticinin değişikliği her gece kaybolursa ekranın anlamı kalmaz. Farklılık gizlenmez, ekranda görünür kalır.
- **Nerede:** `ObisSyncService.SyncAssignmentsAsync`, `AdvisorAssignmentService`, migration `AddStudentObisAdvisor`

### K-23 · Toplu atama: hepsi ya da hiçbiri
> **Geçersiz (6.2):** Uygulamadan atama yapılmıyor (K-146).

- **Durum:** Raporda yoktu. F11 "toplu veya tek tek" diyor, hata durumunu söylemiyor.
- **Değerlendirilen seçenekler:**
  1. Hepsi ya da hiçbiri. **(seçildi)**
  2. Kısmi sonuç: geçerli olanlar atanır, geçersizler listelenir.
- **Karar:** Seçilen öğrencilerden biri bile geçersizse (mezun, başka bölümden, pasif) hiçbir atama yapılmaz. Hata mesajında sorunlu öğrenci numaraları yazar.
- **Neden:** Sonuç her zaman nettir: ya istenen tamamen olur ya hiç olmaz. Ekran zaten atanamayacak öğrencilerin seçilmesine izin vermediği için bu durum nadirdir.

### K-24 · Atama geçmişini yalnızca bölüm yetkilisi görür
- **Durum:** Raporda yoktu. F11 geçmişin tutulmasını istiyor, kimin göreceğini söylemiyor.
- **Değerlendirilen seçenekler:**
  1. Yalnızca bölüm yetkilisi. **(seçildi)**
  2. Danışman da görür (not hariç).
- **Karar:** Atama geçmişini (önceki danışmanlar, tarihler, atama notu) yalnızca bölüm yetkilisi görür. Danışman ve öğrenci yalnızca güncel danışmanı görür.
- **Neden:** En az yetki ilkesi. Atama notu yönetimsel bir bilgidir; görüşme geçmişi zaten yeni danışmana açık (K-18).

### K-25 · Kime atama yapılabilir
> **Geçersiz (6.2):** Uygulamadan atama yapılmıyor (K-146). "Bölümle kaydı süren öğrenci" tanımı (`AdvisorAssignmentRules.IsEnrolledStatus`) senkronizasyonda ve atama listesinde kullanılmaya devam ediyor.

- **Durum:** Raporda yoktu.
- **Karar:**
  - Mezun, ilişiği kesilmiş veya OBİS'te pasif öğrenciye atama yapılamaz.
  - Kaydını donduran öğrenciye atama yapılabilir.
  - Pasif danışmana atama yapılamaz.
  - Danışman OBİS'te pasife alındığında öğrencilerinin ataması otomatik kapatılmaz. Bu öğrenciler ekranda "Danışmanı pasif" uyarısıyla görünür ve yönetici yeniden atar.
- **Neden:**
  - Kaydı donduran öğrenci döndüğünde danışmana ihtiyaç duyacak.
  - Atamaları otomatik kapatmak öğrencileri sessizce danışmansız bırakırdı. Uyarıyla yöneticinin bilinçli olarak yeniden ataması daha güvenli.

### K-26 · Tekli ve toplu atama aynı işlem
> **Geçersiz (6.2):** Uygulamadan atama yapılmıyor (K-146).

- **Durum:** Rapordan (F11, Senaryo 5 adım 3–4).
- **Karar:**
  - Tek öğrenci atamak, bir öğrencilik toplu atamadır; ikisi de aynı endpoint'i kullanır.
  - Tek seferde en fazla 200 öğrenci atanabilir.
  - Öğrenci zaten seçilen danışmandaysa hata verilmez; "değişmedi" olarak sayılır ve yeni kayıt açılmaz.
  - Danışman listesinde her danışmanın mevcut öğrenci sayısı gösterilir.
- **Neden:** Tek bir kod yolu, iki ayrı yoldan daha az hataya açıktır. Senaryo 5, atama sırasında danışmanın öğrenci sayısının görünmesini istiyor.

### K-27 · Sahte veride danışmansız yeni öğrenciler
- **Durum:** Rapordan (Senaryo 5 adım 2: "danışmanı atanmamış öğrenciler listelenir").
- **Karar:** Sahte OBİS verisinde 1. sınıfın son 6 öğrencisi danışmansız gelir.
- **Neden:** Önceden mezunlar dışında her öğrencinin danışmanı vardı. Bu yüzden Senaryo 5'in "yeni kayıtlar" adımı demoda gösterilemiyordu.

---

## Aşama 2.3: Uyarı kuralları

### K-28 · Uyarı eşikleri bölüm bazında, yönetici ayarından
- **Durum:** Rapordan (F7: "yöneticinin belirlediği eşikler"; Bölüm 4: eşikleri bölüm yetkilisi ayarlar). K-16'daki sabit eşiğin yerini aldı.
- **Karar:**
  - Üç eşik var: GANO eşiği, devamsızlık uyarı aralığı (hafta), ders tekrarı eşiği (kaçıncı alış).
  - Eşikler bölüm başına `DepartmentAlertSettings` tablosunda tutulur. Kayıt yoksa varsayılanlar geçerli: 2.00 / 1 hafta / 3. alış.
  - Bölüm yetkilisi "Müfredat ve ayarlar" sayfasından değiştirir. Kaydedince o bölümün uyarıları hemen yeniden değerlendirilir.
  - Değişiklikler audit log'a yazılır.
  - GANO renklendirmesi (liste, detay, grafik) de eşiği sunucudan alır; web'deki sabit kaldırıldı.
- **Neden:** Rapor eşikleri yöneticiye bırakıyor. Bölümler farklı ölçütler kullanabilir.
- **Nerede:** `Application/Alerts/AlertRules.cs`, `AlertService.cs`, `web/src/pages/settings/`

### K-29 · Ders tekrarı uyarısı varsayılan olarak 3. alışta
- **Durum:** Raporda yoktu. Rapor "aynı dersin ikinci tekrarı" diyor ama yorumu belirsiz.
- **Değerlendirilen seçenekler:**
  1. Dersi 3. kez alıyorsa. **(seçildi)**
  2. Dersi 2. kez alıyorsa.
- **Karar:** Varsayılan eşik 3 (ikinci tekrar = üçüncü alış). İlk tekrar uyarı üretmez; detay ekranında yine "Tekrar" rozetiyle görünür. Bölüm yetkilisi 2 yapabilir.
- **Neden:** Raporun lafzına uygun. Tekrar yaygın olduğu için her tekrarı uyarı yapmak "Dikkat" listesini kalabalıklaştırırdı.

### K-30 · Devamsızlık kuralı hafta cinsinden: sınıra ≤ 1 hafta
- **Durum:** Rapordan (F7: "devamsızlık sınırına bir hafta kala").
- **Karar:** `sınır − devamsızlık ≤ aralık` ise uyarı çıkar (varsayılan aralık 1 hafta). Sınır aşılmışsa da uyarı çıkar. Yalnızca güncel dönemin dersleri değerlendirilir. OBİS'te devamsızlık tutulmayan derslerde uyarı üretilmez.
- **Neden:** Tasarım ve OBİS verisi devamsızlığı hafta olarak gösteriyor ("3 / 4 hafta").

### K-31 · Elle takip = en son notun takip işareti
- **Durum:** Raporda yoktu. F7 "elle takip işareti" diyor; 2.1'de notlara zaten takip işareti eklenmişti (Senaryo 2, adım 4).
- **Değerlendirilen seçenekler:**
  1. Mevcut not işaretini kullan. **(seçildi)**
  2. Notlardan bağımsız, ayrı bir öğrenci işareti ekle.
- **Karar:** Öğrencinin en son görüşme notunda takip işareti varsa öğrenci "Dikkat" sayılır. Uyarılar kartında "Takipte · sonraki görüşme …" görünür. Sonraki görüşme takipsiz kaydedilince kendiliğinden kalkar.
- **Neden:** Aynı işi yapan iki ayrı kavram olmaz. Takip işareti her zaman bir görüşmeye dayanır.

### K-32 · "Görüşüldü" not penceresinden, nota bağlı
- **Durum:** Raporda yoktu. Senaryo 6 adım 4 "görüşme yapıldıkça görüşüldü işaretlenir" diyor, nasıl yapılacağını söylemiyor.
- **Değerlendirilen seçenekler:**
  1. Not penceresinden seçilir. **(seçildi)**
  2. Uyarı üzerinde ayrı bir düğme.
  3. İkisi birden.
- **Karar:**
  - Görüşme notu eklerken veya düzenlerken açık uyarılar onay kutusu olarak listelenir. Seçilenler o nota bağlanıp "görüşüldü" olur.
  - Not silinirse veya uyarı seçimden çıkarılırsa uyarı yeniden açılır.
  - Görüşülmüş bir uyarı başka bir notta tekrar seçilemez.
- **Neden:** Hangi görüşmede konuşulduğu izlenebilir. "Görüşüldü" demek için bir görüşme kaydı gerekir.

### K-33 · Uyarılar kayıtlı, değerleri sorguda okunur; yaşam döngüsü
- **Durum:** Rapordan (Senaryo 6: uyarı kaydı oluşturulur; 8.6 adım 6: senkronizasyondan sonra değerlendirilir; Bölüm 11: uyarılar tablosu).
- **Karar:**
  - Uyarılar `Alerts` tablosunda tutulur. Anahtar: öğrenci + tür + dönem + ders; aynı koşul için tek kayıt.
  - Yaşam döngüsü: açık → görüşüldü → koşul kalkınca kendiliğinden kapandı. Aynı dönemde koşul geri dönerse aynı kayıt yeniden açılır.
  - Gösterilen değerler (GANO, "3 / 4 hafta", kaçıncı alış) uyarıda saklanmaz, OBİS tablolarından okunur.
  - Değerlendirme şu durumlarda çalışır: her başarılı senkronizasyondan sonra, eşik değişince (o bölüm için) ve geliştirmede uygulama açılışında. Tekrar çalıştırılabilir; kopya üretmez.
  - Uyarılar sistem tarafından toplu üretildiği için kayıt kayıt audit'lenmez (K-11'deki senkronizasyonla aynı gerekçe).
  - Öğrenci listesine "Durum" sütunu eklendi: kapanmamış uyarı veya takip işareti varsa "Dikkat", yoksa "Normal". Görüşülmüş uyarı, koşul sürdükçe öğrenciyi "Dikkat"te tutar.
- **Neden:** "Görüşüldü" bilgisi ve tarihler kalıcı olmalı, bu yüzden uyarı yalnızca anlık hesaplanamaz. Değerleri kopyalamamak şemayı normalize tutar (ilke 7).
- **Nerede:** `Application/Alerts/AlertEvaluator.cs`, `ObisSyncService`, migration `AddAlerts`

### K-34 · Uyarıları yalnızca danışman görür
- **Durum:** Raporda yoktu (Bölüm 4: "danışman uyarıları takip eder").
- **Karar:** Uyarıları yalnızca öğrencinin aktif danışmanı görür. Öğrenci kendi uyarılarını görmez. Bölüm yetkilisi uyarıları ve "Dikkat" durumunu görmez, bu duruma göre filtreleyemez; yalnızca eşikleri ayarlar. Sistem yöneticisi görmez.
- **Neden:**
  - Öğrenci: "Risk" etiketi gereksiz kaygı yaratabilir (K-20 ile aynı gerekçe).
  - Bölüm yetkilisi: akademik veri görmez (K-10).

---

## Aşama 2.4: Müfredat ve eksik dersler

### K-35 · Müfredat ayrı tabloda; öğrencinin müfredatı tek noktada seçilir
- **Durum:** Rapordan (Bölüm 11: MufredatDersleri; 8.2: yönetici girer). Kullanıcı yapıyı ileriye dönük belirledi.
- **Değerlendirilen seçenekler:**
  1. Bölüm başına tek müfredat. **(seçildi, esnek yapıyla)**
  2. Giriş yılına göre müfredat sürümleri.
- **Karar:**
  - Müfredatlar ayrı bir tabloda (`Curricula`: bölüm, ad, mezuniyet AKTS'si), dersler buna bağlı (`CurriculumCourses`). `DepartmentId` üzerinde unique index yok.
  - Şimdilik bölüm başına tek müfredat kullanılır; bu kuralı servis uygular.
  - Öğrencinin hangi müfredata tabi olduğu **giriş yılı gibi sabit bir kuralla hesaplanmaz**. Seçim yalnızca `ICurriculumResolver`'da yapılır; şimdilik "öğrencinin bölümünün müfredatı".
  - Öğrenciye/gruba müfredat ataması (kaynağı OBİS veya elle) ve eski-yeni ders eşdeğerlik tablosu şimdi yazılmadı; yapı bunlara engel olmuyor.
- **Neden:** Okulda intibak kuralları her müfredat değişikliğinde bölüm kurulunca ayrıca belirleniyor. Şu an bölümde eski ve yeni müfredat birlikte geçerli. Sabit bir kural yanlış sonuç verirdi; bu bilgi ileride OBİS'ten de gelebilir.
- **Nerede:** `Application/Curricula/CurriculumProgressCalculator.cs` (`DepartmentCurriculumResolver`)

### K-36 · Eksik ders karşılaştırması ders koduna göre, tek noktada
- **Durum:** Raporda yoktu (kullanıcının isteği).
- **Karar:**
  - Karşılaştırma yalnızca `CurriculumRules.FindMissingMandatory` içinde yapılır; büyük/küçük harf duyarsız, ders koduna göre.
  - Bir dersin **herhangi bir** kaydında "geçti" varsa ders geçilmiş sayılır. Not yükseltmek için tekrar alınıp kalınsa bile.
  - Eksik dersin durumu üçten biridir: bu dönem alıyor, geçemedi, hiç almadı.
- **Neden:** Eşdeğer dersler eklendiğinde kod eşlemesi tek bir yere eklenir. Yalnızca son kayda bakmak, önceden geçilmiş bir dersi yanlışlıkla eksik gösterirdi.

### K-37 · "Bu dönem açılan ders" = dönemde kaydı olan ders
- **Durum:** Raporda yoktu (kullanıcının isteği).
- **Karar:** Bir ders, güncel dönemde en az bir öğrenci kaydı varsa açılmış sayılır (OBİS ders kayıtları). Kontrol yalnızca `IOfferedCourses`'tadır; ileride OBİS'ten gelecek açılan dersler listesiyle değiştirilebilir.
- **Neden:**
  - Güz/bahar yarıyıl numarasından tahmin etmek yerine gerçek veri kullanılır.
  - Dönem başında, kayıtlar yapılmadan önce hiçbir ders açık sayılmaz; böylece yanlış uyarı çıkmaz.

### K-38 · Eksik ders uyarısı: geride kalmış, açık ve alınmayan zorunlu dersler
- **Durum:** Raporda yoktu. Panel tasarımında "3 zorunlu ders eksik" rozeti var.
- **Değerlendirilen seçenekler:**
  1. Uyarı üretsin, varsayılan eşik 1. **(seçildi)**
  2. Uyarı üretsin, varsayılan eşik 3.
  3. Uyarı üretmesin, yalnızca detayda gösterilsin.
- **Karar:**
  - Bir zorunlu ders şu üç koşulu birlikte sağlarsa sayılır:
    - Planlandığı yarıyıl öğrencinin bulunduğu yarıyıldan önce. Yarıyıl OBİS'teki sınıf ve dönem türünden hesaplanır: güz `2×sınıf−1`, bahar/yaz `2×sınıf`.
    - Ders bu dönem açılmış (K-37).
    - Öğrenci bu dönem dersi almıyor.
  - Sayılan ders sayısı eşiğe ulaşınca uyarı çıkar. Eşik bölüm ayarının 4. alanıdır (varsayılan 1, aralık 1–20).
  - Uyarıda hangi derslerin sayıldığı saklanmaz, her seferinde hesaplanır (K-33).
  - Müfredat değişince bölümün uyarıları yeniden değerlendirilir.
- **Neden:** Öğrencinin şu an alabileceği ama almadığı ders, danışmanın müdahale edebileceği bir risktir.

### K-39 · Yaz döneminde eksik ders uyarısı değerlendirilmez
- **Durum:** Raporda yoktu (plan onaylanırken kullanıcı ekledi).
- **Karar:**
  - Güncel dönem yaz ise eksik ders uyarısı ne açılır ne kapanır; bahardan kalan uyarılar olduğu gibi durur.
  - Güz başında yeniden değerlendirilir: önceki dönemin uyarısı kapanır, koşul sürüyorsa yenisi açılır.
  - Diğer uyarı türleri yazın da değerlendirilir. Eksik ders listesi yazın da görünür.
- **Neden:** Yaz okulu isteğe bağlıdır. Yaz kayıtları, katılmayan öğrencilere uyarı üretmemeli.
- **Nerede:** `CurriculumRules.EvaluatesMissingCourses`, `AlertRules.ReconcilableAlerts`

### K-40 · Müfredat ekrandan, OBİS kataloğundan seçilerek girilir
- **Durum:** Rapordan (8.2: "girilir veya içe aktarılır").
- **Değerlendirilen seçenekler:**
  1. Ekrandan tek tek. **(seçildi)**
  2. Ekran + CSV içe aktarma.
- **Karar:**
  - Bölüm yetkilisi "Müfredat ve ayarlar" sayfasından ders ekler, düzenler (yarıyıl, zorunlu/seçmeli) ve kaldırır. Dersler OBİS kataloğundan aranıp seçilir; ders adı ve AKTS'si kopyalanmaz.
  - Mezuniyet AKTS'si müfredattan gelir; müfredat yoksa ayardaki 240 geçerli. Web'deki sabit kaldırıldı.
  - Geliştirmede demo müfredat otomatik yüklenir.
- **Neden:** Yeni paket ve ayrı doğrulama ekranı gerektirmez. Ders bilgisi tek kaynaktan (OBİS) gelir.
- **Sınırlama:** OBİS kataloğunda henüz olmayan bir ders müfredata eklenemez.

### K-41 · Eksikleri danışman ve öğrenci görür; yalnızca zorunlu dersler
- **Durum:** Rapordan (F8: "eksik kalan zorunlu dersler"; Bölüm 1: danışmanlar görebilecek).
- **Karar:**
  - Eksik dersleri aktif danışman ve öğrencinin kendisi görür; bölüm yetkilisi görmez (K-10).
  - Uyarıyı yine yalnızca danışman görür (K-34).
  - Seçmeli dersler müfredatta tutulur ama eksik hesabına girmez.
- **Neden:** Eksik ders listesi bir risk etiketi değil, transkript bilgisidir; öğrencinin kendi planlaması için yararlıdır.

### K-42 · Sahte veride kaldığı dersi tekrar almayan öğrenci grubu
- **Durum:** Raporda yoktu (demo verisi).
- **Karar:** Sıra numarası 7'nin katı olan öğrenciler, güncel dönemde kaldıkları dersleri tekrar almaz. Testler, demoda açılması gereken her dersin kaydı olduğunu ve eksik ders uyarısı alan öğrenciler bulunduğunu doğrular.
- **Neden:** Önceden kalınan her ders mutlaka tekrar alınıyordu; bu yüzden eksik ders uyarısı demoda hiç görünmüyordu.

### K-43 · Panelde randevu ve mesaj yerine şimdilik takip verisi
- **Durum:** Rapordan farklı (tasarımda "Bekleyen randevu talebi", "Okunmamış mesaj" KPI'ları ve randevu kartları var).
- **Karar:** Mesaj KPI'sı yok (mesajlaşma askıda, K-15). Randevu (3.1) gelene kadar onun yerinde görüşme notlarındaki takip verisi gösterilir. "Takip bekleyen öğrenci" KPI'sı, en son notunda takip işareti olan öğrencileri sayar. "Planlanan görüşmeler" kartı, sonraki görüşme tarihine göre sıralanır; tarihi geçenler en üstte "Gecikti" rozetiyle görünür. Bugünkü görüşme gecikmiş sayılmaz.
- **Neden:** Panelde uydurma ya da boş alan bulunmasın; danışman var olan gerçek veriyle iş görsün. Seçenekler: yer tutucu kartlar (sunumda boş görünür), tamamen gizlemek (panel fakirleşir).
- **Sonra:** 3.1'de randevu KPI'sı ve kartları eklendi → K-56 ile değişti (takip verisi kaldı, sol sütuna indi).

### K-44 · Dikkat listesi sırası
- **Durum:** Raporda yoktu (Senaryo 6: "görüşme yapıldıkça uyarı 'görüşüldü' olarak işaretlenir").
- **Karar:** Sıralama ölçütleri: önce görüşülmemiş açık uyarı sayısı (çoktan aza), sonra son görüşme tarihi (eskiden yeniye, "görüşme yok" en başta), sonra soyad ve ad (Türkçe sıralama). Panelde ilk 5 öğrenci gösterilir; "Tümünü gör" bağlantısı öğrenci listesini "Dikkat" filtresiyle açar. Kural `AdvisorDashboardRules.OrderAttention`'dadır ve birim testlidir.
- **Neden:** Görüşülmüş uyarısı ya da yalnızca takip işareti olan öğrenci zaten ele alınmıştır; sona kalmalıdır. Planda ayrıca "görüşülmemiş uyarısı olan önce" diye bir kademe vardı. Mutasyon kontrolünde bunun sayı sıralamasıyla aynı işi yaptığı görüldü ve kaldırıldı.

### K-45 · Satırda tek ana rozet + "+N"
- **Durum:** Raporda yoktu (tasarımda her satırda tek rozet var).
- **Karar:**
  - Sunucu uyarıları türe göre gruplar ve öncelik sırasıyla döner: önce görüşülmemiş olanlar, sonra GANO > devamsızlık > ders tekrarı > eksik ders.
  - İlk grup ana rozettir. Diğer uyarılar ve takip işareti "+N" olarak gösterilir; tam metin ekran okuyucuya ve ipucuna verilir.
  - Görüşülmüş uyarının rozeti nötr renkte olur ve yanında "görüşüldü" yazar. Yalnızca takip işareti olan öğrencide rozet "Takip" olur.
  - Rozet metnini web üretir (`lib/dashboard.ts`).
  - Değerler canlı okunur (K-33): GANO, kaçıncı alış ve eksik ders sayısı. Eksik ders sayısı yalnızca gösterilen öğrenciler için `CurriculumRules.CountForAlert` ile hesaplanır.
- **Neden:** Tasarıma sadık kalınır, satır taşmaz ve bilgi de kaybolmaz.

### K-46 · "Dikkat" tanımı tek noktada
- **Durum:** Raporda yoktu.
- **Karar:** "Kapanmamış uyarı veya en son notta takip işareti" ifadesi `Students/StudentAttention.cs`'e taşındı. Öğrenci listesi (filtre ve sütun) ile panel bu ifadeyi kullanır. Takip işareti yalnızca en son notta geçerlidir; eski nottaki işaret sayılmaz.
- **Neden:** Paneldeki sayı, listenin "Dikkat" filtresindeki toplamla her zaman aynı olmalıdır. Bu eşitlik entegrasyon testiyle ve uçtan uca denemeyle doğrulanır.

### K-47 · Panel kapsamı ve audit
- **Durum:** Raporda yoktu.
- **Karar:** Panel, danışmanın aktif atanmış ve aktif (OBİS'te pasife alınmamış) öğrencilerini sayar; bu, öğrenci listesinin varsayılanıyla aynıdır. Panel bir özet/liste görünümü olduğu için audit log'a yazılmaz; öğrenci detayı açıldığında loglama sürer. Endpoint `GET /api/advisor/dashboard` yalnızca danışmana açıktır: hem controller'da rol niteliği hem serviste kontrol vardır.
- **Neden:** En az yetki ilkesi ve detay görüntülemenin loglanması (F14) korunur. Her panel açılışında öğrenci başına log yazmak gürültü üretirdi.

## Aşama 3.1: Randevu sistemi

### K-48 · Müsaitlik haftalık tekrarlayan aralıklar
- **Durum:** Rapordan (F9; Bölüm 12: "danışmanın haftalık müsait saatleri").
- **Karar:** Danışman "Pazartesi 10:00–11:00" gibi aralıklar girer (`AdvisorAvailabilities`); sistem bunları her hafta dilimlere böler. Yalnızca hafta içi, 08:00–20:00 arası; aynı gündeki aralıklar çakışamaz. Liste bütün olarak değiştirilir (`PUT /api/availability/me`); aynı aralıklar yeniden gönderilirse kayıtlara dokunulmaz. Değişiklik mevcut randevuları etkilemez. Randevu en fazla 28 gün sonrası için alınır (`Appointments:BookingHorizonDays`). Hafta seçilmemişse ve bu haftanın bütün dilimleri geçmişse sonraki hafta açılır.
- **Neden:** Danışmanların saatleri dönem boyunca büyük ölçüde sabittir; her hafta yeniden girmek gereksiz iş olurdu. Seçenekler: tarihli dilimler (esnek ama zahmetli), haftalık + tarih kapatma (ek tablo ve ekran; tatil/izin için danışman şimdilik talebi reddeder veya aralığı geçici kaldırır).

### K-49 · Sabit 20 dakikalık dilim ızgarası ve çakışma garantisi
- **Durum:** Raporda yoktu (süre tasarımdan: "Görüşmeler 20 dakikadır").
- **Karar:** Dilim süresi tüm danışmanlar için tek ayardır (`Appointments:SlotMinutes = 20`); müsaitlik ve randevu saatleri bu ızgaraya uyar (10:00, 10:20 …). Çakışma kuralı saf ve birim testlidir (`AppointmentRules.Overlaps`: uç uca dilimler çakışmaz). Bekleyen, saat önerilmiş ve onaylı randevular dilimi tutar; reddedilen ve iptal edilenler dilimi boşaltır. Son garanti veritabanındadır: `UX_Appointments_AdvisorSlot` unique index'i `(AdvisorId, Date, StartTime)` üzerinde, dilimi tutan durumlarla filtrelidir. Izgara sayesinde "çakışma" = "aynı başlangıç" olur. İki öğrenci aynı anda aynı dilime talep gönderirse ikincisi 409 alır.
- **Neden:** Uygulamadaki kontrol ile kayıt arasında yarış olabilir; veritabanı kuralı bunu kesin kapatır. Danışman başına farklı süre, index garantisini kaldırıp kontrolü yalnızca uygulamaya bırakırdı.

### K-50 · Öğrenci başına en fazla 2 açık talep
- **Durum:** Raporda yoktu.
- **Karar:** Bir öğrencinin aynı anda en fazla 2 açık talebi (onay bekleyen + kendisine saat önerilmiş) olabilir. Onaylı randevular ve süresi dolmuş talepler sayılmaz. Sınır dolunca form pasifleşir; sunucu 400 döner.
- **Neden:** Danışmanın takvimini tek öğrencinin doldurmasını önlemek; yine de farklı iki konu için talep açılabilsin (kullanıcı tercihi; önerilen 1'di).

### K-51 · "Başka saat öner" öğrencinin kabulüyle kesinleşir
- **Durum:** Raporda yoktu (Senaryo 3: "onaylar ya da yeni saat önerir").
- **Karar:** Danışman kendi müsait dilimlerinden birini önerir; randevu `Proposed` olur ve önerilen dilimi tutar, ilk istenen saat boşalır (`RequestedDate/RequestedStartTime` saklanır, "Saat değişti → 23 Eyl" rozeti buradan). Öğrenci "Kabul et" derse onaylanır, "İptal et" derse kapanır. Danışman yeniden önerebilir veya öneriyi geri çekebilir (ret).
- **Neden:** Öğrencinin rızası olmadan randevu kesinleşmemeli; öneri doğrudan onay olsaydı öğrenci uymayan bir saate bağlanırdı.

### K-52 · Saati geçen randevunun durumu hesaplanır
- **Durum:** Raporda yoktu.
- **Karar:** Arka plan işi yok. Saati geçmiş açık talep ekranda "Süresi doldu", saati geçmiş onaylı randevu "Sonuç bekliyor" görünür (`AppointmentRules.EffectiveStatus`; saklanmaz). Yanıt, kabul ve iptal randevu başlamadan; "tamamlandı / gelmedi" ancak başladıktan sonra yapılabilir. Yanlış işaret düzeltilebilir (Completed ↔ NoShow). Tüm geçişler tek tabloda (`CanTransition`) ve birim testlidir; geçersiz geçiş 409 döner. Eşzamanlı işlemler `RowVersion` ile 409'a çevrilir.
- **Neden:** Zamanlanmış görev 4.2'de gelecek; o güne kadar saklanan durumun saatle çelişmemesi için hesaplanan durum en basit ve tutarlı yol. "Kendiliğinden tamamlandı" seçeneği yanlış kayıt üretirdi.

### K-53 · Tek saat noktası: IAppClock (Europe/Istanbul)
- **Durum:** Raporda yoktu. Kullanıcı ek isteği.
- **Karar:** "Bugün" ve "şimdi" sunucunun saat diliminden değil, ayardaki saat diliminden (`Academic:TimeZoneId`, varsayılan `Europe/Istanbul`) `TimeZoneInfo` ile tek bir yerde hesaplanır (`Application/Common/AppClock.cs`). Geçersiz saat dilimi açılışta hata verir. Daha önce `TimeProvider.GetLocalNow()` kullanan her yer (görüşme notları, dönem takvimi, panel, danışman atama, sahte OBİS, demo notlar) ve OBİS senkronizasyonundaki UTC tarihli "bugün" bu noktaya geçti. Randevu tarih ve saati Türkiye duvar saati olarak `date` + `time` sütunlarında saklanır; `DateTime` kullanılmaz çünkü veritabanındaki tüm `DateTime` değerleri UTC'ye çevrilir. Damgalar (`CreatedAt` vb.) UTC kalır.
- **Neden:** Uygulama UTC'de çalışan bir sunucuya kurulursa gece 00:00–03:00 arası "bugün" bir gün geride kalırdı. Birim testi, sunucu saat dilimi UTC iken Türkiye saatinin döndüğünü doğrular.

### K-54 · Randevu erişim kuralları
- **Durum:** Rapordan (Bölüm 4 yetki tablosu, tasarım ilkesi 3).
- **Karar:** Öğrenci yalnızca kendi randevularını görür; talebi yalnızca o anki aktif danışmanına açar, danışman istemciden alınmaz. Danışman yalnızca kendisine ait ve öğrencisi kendisine **aktif** atanmış randevuları görür ve yanıtlar (`IStudentAccessPolicy`); yeni danışman da eski danışmanın randevusunu görmez. Bölüm ve sistem yöneticisi randevu verisi görmez. Rol kontrolü hem controller'da hem serviste; düğmeleri sunucunun bayrakları (`canApprove`, `canCancel`, `canAccept`, `canMarkOutcome` …) belirler. Danışman onaylı randevuyu ancak açıklamayla iptal eder. Açıklama ve yanıt notları audit log'a maskeli yazılır.
- **Neden:** En az yetki; danışman değişince erişim yeni danışmana geçer kuralının randevuya uzantısı.

### K-55 · Danışman değişince açık randevular iptal edilir
- **Durum:** Raporda yoktu.
- **Karar:** Öğrencinin aktif ataması değişince ya da kapanınca, eski danışmanla olan başlamamış açık talepleri ve onaylı randevuları sistem tarafından iptal edilir (`CancelledByRole = "System"`, "Danışmanınız değiştiği için randevu iptal edildi."). Bu, atamayla aynı transaction'da yapılır; hem bölüm yetkilisinin ataması hem OBİS senkronizasyonu için geçerlidir. Geçmiş kayıtlara dokunulmaz.
- **Neden:** Aksi halde eski danışmanın erişemediği bir randevu takvimde kalır ve öğrencinin açık talep hakkını tüketirdi. Öğrenci yeni danışmanından hemen randevu alabilir. Bildirim 3.3'te.

### K-56 · Panelde randevu KPI'sı ve kartları
- **Durum:** Rapordan farklı (K-43'ü günceller; tasarımda mesaj KPI'sı da var).
- **Karar:** KPI'lar dört kutu: öğrenci, dikkat, **bekleyen randevu talebi** ("En eskisi 2 gün önce"), takip bekleyen (tasarımdaki mesaj kutusunun yerinde). Sağ sütunda "Bekleyen talepler" (Onayla / Başka saat öner, en eskisi önce, 3 tane + "N talep daha") ve "Yaklaşan randevular" (en yakını önce). "Planlanan görüşmeler" (takip) sol sütunda dikkat kartının altına indi; iki kaynak karışmaz. Başlık cümlesi: "Önümüzdeki 7 günde N randevunuz ve M bekleyen talebiniz var". Süresi dolmuş talepler sayılmaz; yalnızca aktif öğrenciler (K-47).
- **Neden:** Takip tarihi saatsizdir ve randevudan farklı bir iştir; tek listede karışırdı. Kullanıcı tercihi.

### K-57 · Tamamlanan randevudan görüşme notu
- **Durum:** Raporda yoktu.
- **Karar:** "Tamamlandı" işaretlenince ve geçmiş listesinde "Görüşme notu yaz" bağlantısı çıkar; öğrenci detayını `?not=yeni&tarih=…&tur=…&konu=…` ile açar ve mevcut not formu bu değerlerle dolu gelir. Adresteki değerler yalnızca geçerliyse kullanılır. Şema değişmedi; not isteğe bağlıdır.
- **Neden:** Danışmana iş yükü bindirmeden kayıt alışkanlığını desteklemek. Zorunlu bağlı not (MeetingNotes'a `AppointmentId`) mevcut tabloyu değiştirir ve "tamamlandı"yı nota bağlardı.

## Aşama 3.2: Belge yükleme

### K-58 · Belge türleri sabit; "Diğer" için açıklama zorunlu
- **Durum:** Raporda yoktu (türler tasarım 14'ten).
- **Karar:** Türler kodda enum: Staj belgesi, Dilekçe, Ders muafiyet talebi, Diğer. "Diğer" seçilince açıklama zorunludur (kullanıcı isteği). Kural sunucuda (`DocumentRules.ValidateDetails`); arayüz etiketi "Açıklama" olur ve alanı zorunlu işaretler.
- **Neden:** Danışman belgenin ne olduğunu anlayabilsin. Yönetici ekranından tür yönetimi ek tablo ve ekran gerektirirdi; yeni tür gerekirse koda eklenir.

### K-59 · Dosya türü imzadan denetlenir; diskte GUID adla saklanır
- **Durum:** Rapordan (F10: PDF/JPG/PNG, boyut sınırı; CLAUDE.md ilke 8).
- **Karar:** Sunucu dosyanın ilk baytlarına bakar (`%PDF-`, JPEG `FF D8 FF`, PNG imzası). Uzantı imzayla uyuşmalı; en fazla 10 MB (tam 10 MB geçer). Dosya `Documents:StoragePath` klasörüne sunucuda üretilen GUID adla, uzantısız yazılır; istemcinin verdiği ad diske gitmez (yol geçişi olmaz), yalnızca kısaltılıp temizlenerek veritabanında gösterim adı olarak tutulur. Önce dosya yazılır, kayıt başarısız olursa silinir; silmede önce kayıt, sonra dosya. İndirmede içerik türü sunucunun tespit ettiği türdür, `X-Content-Type-Options: nosniff` eklenir. Yeni paket yok; virüs taraması kapsam dışı (kurulumda Bilgi İşlem'in taraması önerilir).
- **Neden:** Yalnızca uzantıya bakmak, adı .pdf yapılmış bir program dosyasını kabul ederdi.

### K-60 · Düzeltilmiş sürüm önceki belgeye bağlanır
- **Durum:** Raporda yoktu (Senaryo 4: "düzeltme istendi").
- **Karar:** "Düzeltme istendi" denen belgenin satırında "Düzeltilmiş sürümü yükle" çıkar; yeni belge `ReplacesDocumentId` ile öncekine bağlanır, türü öncekinden alınır. Bir belgenin en fazla bir düzeltilmiş sürümü olur (`UX_Documents_Replaces`). Önceki belge "Yerine yenisi gönderildi" görünür; bu durum saklanmaz, bağlı sürüm olup olmadığından hesaplanır. Düzeltilmiş sürüm geri çekilirse önceki belge yeniden düzeltilebilir.
- **Neden:** Danışman hangi düzeltmenin hangi belgeye ait olduğunu eşleştirmek zorunda kalmasın; geçmiş korunur.

### K-61 · Öğrenci yalnızca incelenmemiş belgesini geri çeker
- **Durum:** Raporda yoktu.
- **Karar:** Durumu "Bekliyor" olan belgeyi sahibi öğrenci silebilir ("Geri çek"); dosya diskten de silinir, silme audit log'a yazılır. İncelenmiş belge silinmez (409). Danışman belge silmez. İnceleme yalnızca bekleyen belgeye yapılır; yeniden inceleme yok.
- **Neden:** Yanlış dosyayı düzeltme imkânı, ama danışmanın inceleme kaydı kaybolmasın.

### K-62 · Belge erişimi
- **Durum:** Rapordan (Bölüm 4 yetki tablosu, tasarım ilkesi 3).
- **Karar:** Belgeler öğrenciye aittir. Öğrenci yalnızca kendi belgelerini yükler, görür, indirir. Danışman yalnızca kendisine aktif atanmış öğrencilerin belgelerini (önceki danışman dönemindekiler dahil) görür, indirir ve inceler; eski danışman erişimini kaybeder, bekleyen belge yeni danışmanın listesine geçer (görüşme notlarıyla aynı kural). Bölüm ve sistem yöneticisi belge görmez. Danışman menüsünde "Belgeler" (`/belgeler`), öğrenci detayında "Belgeler" kartı var.
- **Neden:** En az yetki; danışman değişince süreç kesilmesin.

### K-63 · İndirme yetkili istekle; görüntüleme audit log'a yazılır
- **Durum:** Raporda yoktu.
- **Karar:** Access token yalnızca bellekte tutulduğu için (K-6) düz bağlantı kullanılamaz; web dosyayı yetkili `fetch` ile Blob olarak alır. "İndir" kaydeder, "Görüntüle" tıklama anında açılan sekmede gösterir (açılır pencere engelleyicisine takılmamak için). Her indirme/görüntüleme `DocumentDownloaded` olarak audit log'a yazılır (dosya adı yazılmaz). Yükleme ilerlemesi için `XMLHttpRequest` kullanılır (fetch ilerleme bildirmez); 401'de oturum bir kez yenilenip tekrar denenir, X ile iptal edilebilir.
- **Neden:** Öğrenci verisinin görüntülenmesi KVKK açısından izlenebilir olmalı (F14).

### K-64 · Öğrenci başına en fazla 10 bekleyen belge
- **Durum:** Raporda yoktu.
- **Karar:** İncelenmeyi bekleyen 10 belgesi olan öğrenci yenisini yükleyemez (400; form pasif ve açıklamalı). İncelenmiş belgeler sayılmaz.
- **Neden:** Sunucu diskinin bir hesapla doldurulmasına karşı basit bir güvenlik sınırı.

## Aşama 3.3: Sistem içi bildirimler

### K-65 · Periyodik sorgu; zil, /bildirimler ve menü rozetleri
- **Durum:** Raporda yoktu (F12 "sistem içi bildirim").
- **Karar:** Web okunmamış sayısını ve menü rozetlerini `GET /api/notifications/summary` ile 60 saniyede bir ve sekme odaklanınca sorar; randevu, belge ve bildirim işlemlerinden sonra hemen yeniler. Üst bardaki zil son 10 bildirimi açar (tıklanan okundu olur, bağlantıya gidilir; "Tümünü okundu işaretle"; Esc ile kapanır). Sayfalı `/bildirimler` (Tümü / Okunmamış) tüm rollere açıktır. Danışmanın menüsünde Randevular ve Belgeler yanında bekleyen sayı rozeti var (tasarım 4); sayılar panelle aynı kuralla canlı hesaplanır.
- **Neden:** Yeni paket gerekmez ve mobil (3.5) aynı endpoint'i kullanır; en fazla 1 dakikalık gecikme danışmanlık için yeterli. SignalR seçeneği bağlantı ve kimlik yönetimi getirirdi.

### K-66 · Alıcı kişidir, kullanıcı hesabı değil
- **Durum:** Raporda yoktu.
- **Karar:** `Notifications` satırı `RecipientStudentId` ya da `RecipientAdvisorId` taşır (tam olarak biri; check constraint). Kullanıcı, hesabındaki öğrenci/danışman kimliğiyle kendi bildirimlerini görür; bölüm ve sistem yöneticisi boş liste alır. Sistem yöneticisi bildirimi (senkronizasyon hatası) 4.2'de eklenecek.
- **Neden:** Hesabı henüz açılmamış öğrencinin bildirimi kaybolmaz; Application katmanı Identity'ye bağımlı olmaz.

### K-67 · Bildirim işlemle aynı kayıtta üretilir; metin anlık saklanır
- **Durum:** Raporda yoktu.
- **Karar:** `INotifier` bildirimi DbContext'e ekler ama kaydetmez; çağıran servisin `SaveChanges`'ı ve transaction'ı içinde kalıcı olur (ör. dolu dilim 409'unda bildirim de oluşmaz). Başlık, metin ve bağlantı oluşturulduğu anki hâliyle saklanır (`NotificationTexts`, birim testli). Üretim noktaları: randevu talebi, onay, ret, öneri, önerinin kabulü, iptal (tamamlandı/gelmedi bildirim üretmez); belge yükleme (öğrencinin o anki aktif danışmanına; yoksa bildirim yok) ve inceleme; danışman değişimi (elle atama ve OBİS senkronizasyonu); uyarı değerlendirmesi. İlk kurulum senkronizasyonu ve açılış değerlendirmesi bildirim üretmez (`notify: false`).
- **Neden:** Kayıt ile bildirim tutarsız kalmasın; bildirim geçmişi sonradan değişen veriden etkilenmesin.

### K-68 · Serbest açıklamalar bildirime kopyalanmaz
- **Durum:** Raporda yoktu. Kullanıcı isteği (plan onayında).
- **Karar:** Bildirimde yalnızca olay yazar: "Randevu talebiniz reddedildi · 28 Eki 2026, 14:00", "Belgeniz için düzeltme istendi · Staj belgesi". Ret/iptal gerekçesi, öneri ve düzeltme notu, randevu ve belge açıklaması ile dosya adı bildirim metnine girmez; `NotificationTexts` bu metinleri parametre olarak hiç almaz. Açıklama bağlantıdaki sayfada görünür. Entegrasyon testi ve mutasyon kontrolü bunu sabitler.
- **Neden:** Hassas olabilecek metin bildirimler tablosuna ikinci kez kaydedilmesin (KVKK, veri minimizasyonu).

### K-69 · Uyarı ve atama bildirimleri danışmana gün içi özet
- **Durum:** Rapordan (F12 uyarı bildirimi); ayrıntılar kullanıcı kararı.
- **Karar:** Değerlendirmede (senkronizasyon, eşik veya müfredat değişikliği) açılan ya da yeniden açılan uyarılar, öğrencinin aktif danışmanına tek özet olarak gider: "4 öğrencide yeni uyarı: GANO, devamsızlık". Öğrenciye uyarı bildirimi gitmez (K-34). Görüşme notu silindiği için yeniden açılan uyarı bildirim üretmez (kullanıcı eklemesi). Aynı danışmanın aynı gün okunmamış özeti varsa yenisi açılmaz, mevcut özet güncellenir (öğrenci ve tür kümeleri birleştirilir; aynı öğrenci sayıyı artırmaz); okunduysa yeni özet açılır (kullanıcı eklemesi). Veritabanı da gün içi tek okunmamış özeti garanti eder (`UX_Notifications_OpenGroup`). Danışman değişiminde öğrenciye "Danışmanınız değişti" (iptal edilen randevu sayısıyla), yeni danışmana aynı kuralla "N öğrenci danışmanlığınıza atandı" özeti gider; eski danışmana bildirim gitmez.
- **Neden:** Gece senkronizasyonu veya eşik değişikliği onlarca uyarı açabilir; tek tek bildirim zili anlamsız kılardı.

### K-70 · Eski danışman, öğrencinin bildirimlerini artık görmez
- **Durum:** Raporda yoktu.
- **Karar:** Tek öğrenciyle ilgili bildirimlerde `RelatedStudentId` tutulur. Danışmanın listesi ve okunmamış sayısı, öğrenci artık kendisine aktif atanmış değilse bu bildirimleri göstermez.
- **Neden:** En az yetki: erişimi biten danışman öğrencinin adını ve randevu bilgisini görmeye devam etmesin (görüşme notlarındaki erişim kuralının uzantısı).

### K-71 · Bildirimler audit log'a yazılmaz
- **Durum:** Raporda yoktu.
- **Karar:** `Notification` `IAuditedEntity` değildir; okundu işaretleri de loglanmaz.
- **Neden:** Bildirim, zaten loglanan bir işlemin (randevu, belge, atama) türetilmiş kaydıdır; her okundu işaretini loglamak gürültü üretirdi.

### K-72 · Öğrenci ana sayfası tek özet uç noktasından
- **Durum:** Rapordan (Bölüm 4 ve 12: danışman bilgisi, yaklaşan randevu, akademik özet); uç nokta kullanıcı kararı.
- **Karar:** `GET /api/student/dashboard` (yalnızca öğrenci, kendi verisi; `IStudentAccessPolicy`) danışman bilgisi, akademik özet, yaklaşan randevu ve yanıt bekleyen öneriler, belge durumu sayıları ve paylaşılan son 3 notu tek yanıtta döner. Çağrı başına tek `StudentViewed` audit kaydı yazılır.
- **Neden:** Mevcut uç noktaları birleştirmek 6–7 istek ve her biri için ayrı audit kaydı demekti; mobil ana sayfa da aynı veriyi kullanacak (danışman paneli kalıbı, K-56).

### K-73 · Öğrenciye GANO nötr; yalnızca devamsızlık sınıra yakınsa vurgulanır
- **Durum:** Raporda yoktu.
- **Karar:** GANO eşiği, uyarılar ve "Dikkat" durumu öğrenci yanıtında alan olarak hiç yoktur; GANO ve dönem ortalaması renksiz gösterilir. Devamsızlığı sınıra bir hafta (bölüm ayarı) kalan ders turuncu ve "Sınıra yakın" rozetlidir. Zorunlu derslerde yalnızca planlandığı yarıyılı geçmiş olanların sayısı nötr metinle yazılır.
- **Neden:** K-34 ile aynı gerekçe ("risk" etiketi kaygı yaratır); devamsızlık ise öğrencinin derse gitmek için bilmesi gereken somut bir bilgidir.

### K-74 · Öğrencinin not listesi ayrı uç nokta ve ayrı tip; tam liste yalnızca danışmana
- **Durum:** Raporda yoktu (kullanıcı eklemesi, onay sırasında).
- **Karar:** Öğrenci kendisiyle paylaşılan notları `GET /api/student/meeting-notes` ile `SharedNoteSummary` tipinde alır. Bu tipte takip işareti, sonraki görüşme tarihi, ele alınan uyarılar, paylaşım bayrağı ve düzenleme yetkileri alan olarak yoktur. `GET /api/students/{id}/meeting-notes` yalnızca danışmana açıktır (controller ve servis).
- **Neden:** Önceki uç nokta bu değerleri öğrenciye boşaltarak dönüyordu; gizlilik "boşaltmayı unutmamaya" bağlıydı. Aynı uç noktada role göre iki tip OpenAPI'de `oneOf` üretip TS tiplerini bozacağı için ayrı uç nokta seçildi.

### K-75 · Ana sayfada öneri kabul edilir; ret ve iptal Randevularım'da
- **Durum:** Raporda yoktu.
- **Karar:** Danışmanın önerdiği saat ana sayfadan "Kabul et" ile kabul edilebilir; reddetmek (iptal, açıklamalı) Randevularım'dadır. Belgeler ana sayfada yalnızca sayı olarak görünür (düzeltme istenen, incelemede).
- **Neden:** Tek tıkla yapılan olumlu işlem ana sayfada kolaylık sağlar; açıklama isteyen işlemler kendi ekranında kalır.

### K-76 · Öğrenci detayında randevular kartı
- **Durum:** Rapordan (Bölüm 12: öğrenci detayında randevular).
- **Karar:** Danışmanın öğrenci detayında, bu danışmanla olan randevular sayfalı bir kartta (tarih, konu, tür, durum) listelenir; tamamlanan randevuda "Görüşme notu yaz" bağlantısı vardır. Onay, öneri ve sonuç işaretleme Randevular ekranında kalır.
- **Neden:** Uç nokta (`studentId` filtresi) 3.1'den beri hazırdı; görüşme öncesi geçmişi tek sayfada görmek danışmanın işini kolaylaştırır.

### K-77 · Mobil uygulama üç alt adımda
> **Geçersiz (10.2):** Mobil uygulama kaldırıldı (K-205).

- **Durum:** Raporda yoktu (yol haritası 3.5 tek adımdı).
- **Karar:** 3.5 üç alt adıma bölündü: 3.5.1 iskelet, giriş ve kurulum, rol bazlı sekmeler; 3.5.2 öğrenci ekranları; 3.5.3 danışman ekranları. Her birinin ayrı planı, onayı ve commit'i var.
- **Neden:** Tek adım çok büyük olurdu. Oturum altyapısı önce kendi testleriyle oturursa ekran adımları onun üzerine güvenle kurulur.

### K-78 · Doğrulama Android emülatöründe, API 10.0.2.2 üzerinden
> **Geçersiz (10.2):** Mobil uygulama kaldırıldı (K-205).

- **Durum:** Raporda yoktu.
- **Karar:** Mobil, `Pixel_6_API_34` emülatöründe Expo Go ile denenir. API adresi `EXPO_PUBLIC_API_URL`'den okunur; varsayılanı `http://10.0.2.2:5249`. Bu adres emülatörün bilgisayardaki localhost'a ulaştığı adrestir. Metro `adb reverse tcp:8081 tcp:8081` + `npx expo start --localhost` ile bağlanır.
- **Neden:** Kurulu emülatör var, fiziksel cihaz ve aynı ağ gerekmez. `--android` bayrağı yavaş emülatörde adb sorgusunda zaman aşımına uğruyordu.

### K-79 · Gezinme expo-router ile
> **Geçersiz (10.2):** Mobil uygulama kaldırıldı (K-205).

- **Durum:** Raporda yoktu.
- **Karar:** Dosya tabanlı gezinme için `expo-router` kullanıldı. Rotalar `src/app/` altında; rol sekmeleri `ogrenci/` ve `danisman/` bölümlerinde. Test dosyaları `src/app`'e konmaz, çünkü expo-router onları rota sayar. Bunu bir test denetler.
- **Neden:** Expo'nun önerdiği ve web'deki dosya düzenine benzeyen çözüm; rol grupları ve yönlendirme `_layout` dosyalarında kolayca kurulur.

### K-80 · Mobilde token saklama: access bellekte, refresh SecureStore'da
> **Geçersiz (10.2):** Mobil uygulama kaldırıldı (K-205).

- **Durum:** K-5 ve K-6'nın mobil tarafı.
- **Karar:** Access token yalnızca bellekte tutulur, refresh token `expo-secure-store`'da. Mobil `X-Auth-Client` başlığı göndermez; refresh token'ı yenileme ve çıkışta istek gövdesinde gönderir. Giriş, yenileme, şifre değişikliği ve KVKK onayından dönen `AuthResponse` ile yeni token yazılır. Eşzamanlı 401'ler tek yenilemeyi bekler (single-flight). Backend'de değişiklik yapılmadı.
- **Neden:** Mobilde çerez yok. SecureStore cihazın şifreli deposudur (Android Keystore). Başlık gönderilirse sunucu token'ı çerezde arar ve yenileme bozulur.

### K-81 · Refresh token yalnızca sunucu açıkça reddedince silinir
> **Geçersiz (10.2):** Mobil uygulama kaldırıldı (K-205).

- **Durum:** Raporda yoktu (kullanıcı eklemesi, onay sırasında).
- **Karar:** Yenileme sonucu üç türdür: `ok`, `rejected` (400/401), `unreachable` (ağ hatası, 15 sn zaman aşımı, 5xx). Token yalnızca `rejected`'da silinir. Açılışta `unreachable` olursa "Sunucuya bağlanılamadı" ve "Tekrar dene" gösterilir. Oturum içinde bağlantı koparsa istek `NetworkError` ile düşer, kullanıcı çıkış yaptırılmaz.
- **Neden:** Mobil ağ sık kopar. Her bağlantı sorununda token silinseydi kullanıcı sürekli yeniden giriş yapmak zorunda kalırdı.

### K-82 · Yönetici rolleri mobilde "web gerekli" ekranına düşer
> **Geçersiz (10.2):** Mobil uygulama kaldırıldı (K-205).

- **Durum:** CLAUDE.md ilke 6'nın uygulaması.
- **Karar:** Giriş sonrası sıra önce şifre değişikliği, sonra KVKK onayı, sonra role göre yönlendirme. `Advisor` `/danisman`'a, `Student` `/ogrenci`'ye gider. `DepartmentAdmin` ve `SystemAdmin` `/web-gerekli`'ye düşer: "Yönetim ekranları web'de" mesajı ve çıkış. Her grubun `_layout`'u yanlış rolü yönlendirir. Bu yalnızca arayüz içindir; yetki kontrolü sunucudadır.
- **Neden:** Mobil, öğrenci ve danışmanın günlük işlerine odaklanır. Yöneticiye boş ya da yarım ekran göstermek yerine açık bir yönlendirme verilir.

### K-83 · API tipleri web'deki openapi-typescript ile üretilir
> **Geçersiz (10.2):** Mobil uygulama kaldırıldı (K-205).

- **Durum:** Raporda yoktu.
- **Karar:** Mobilde `openapi-typescript` kurulmadı. `npm run api:types` web'deki paketi (`../web/node_modules`) kullanıyor; üretilen `schema.d.ts` web'dekiyle aynı. Test kütüphanelerinin peer çakışması için ayrıca `react-dom` eklendi.
- **Neden:** Paket, mobilin TypeScript 6 sürümüyle peer çakışması veriyor. Zorla kurmak yerine zaten kurulu olanı kullanmak daha güvenli.

### K-84 · Yazı tipi yüklemesi için 4 saniye üst sınır
> **Geçersiz (10.2):** Mobil uygulama kaldırıldı (K-205).

- **Durum:** Raporda yoktu (emülatör denemesinde bulunan hata).
- **Karar:** IBM Plex Sans yüklenirken `Loading` gösterilir. 4 sn içinde yüklenmezse uygulama sistem yazı tipiyle açılır.
- **Neden:** Kök düzen yazı tipini sonsuza kadar beklediği için yükleme takılınca uygulama boş ekranda kalıyordu.

### K-85 · Mobilde formlar ayrı ekran; sayfalama "Daha fazla göster"
> **Geçersiz (10.2):** Mobil uygulama kaldırıldı (K-205).

- **Durum:** Raporda yoktu.
- **Karar:** Randevularım ve Belgelerim sekmeleri kendi içinde Stack'tir: liste → talep formu (`randevular/yeni`) ve liste → yükleme (`belgeler/yukle`, düzeltilmiş sürümde `?yerine=`). Geri tuşu listeye döner. "Tüm notlar" sekme çubuğunda görünmeyen ayrı bir ekrandır. Listeler sunucunun `page`/`pageSize` sayfalamasıyla, "Daha fazla göster" düğmesi ve aşağı çekip yenilemeyle gösterilir.
- **Neden:** Dar ekranda form ile listeyi aynı sayfada tutmak kaydırmayı zorlaştırır. Sayfa numaralı gezinme mobilde alışılmış değildir.

### K-86 · Öğrenci belgesini telefonda açar: indir + paylaş sayfası
> **Geçersiz (10.2):** Mobil uygulama kaldırıldı (K-205).

- **Durum:** Raporda yoktu (kullanıcı kararı).
- **Karar:** "Aç", dosyayı Bearer token'la uygulamanın önbellek klasörüne indirir (`expo-file-system`), sonra telefonun "Birlikte aç / Paylaş" sayfasını açar (`expo-sharing`). Sunucudan gelen dosya adı temizlenir; böylece klasör dışına yazılamaz. İndirme sunucuda zaten audit'lidir.
- **Neden:** Öğrenci gönderdiği belgeyi kontrol edebilmeli. Uygulamaya PDF görüntüleyici gömmek yerine telefonun kendi uygulamaları kullanılır.

### K-87 · Mobilde dosya yalnızca dosya seçiciden seçilir
> **Geçersiz (10.2):** Mobil uygulama kaldırıldı (K-205).

- **Durum:** Raporda yoktu (kullanıcı kararı).
- **Karar:** Belge `expo-document-picker` ile seçilir (PDF/JPG/PNG). Kamerayla çekme yoktur. Uzantı, boş dosya ve 10 MB istemcide ön kontrol edilir; asıl denetim (dosya imzası dahil) sunucudadır. Yükleme `XMLHttpRequest` ile yapılır (ilerleme çubuğu, iptal); 401'de oturum bir kez yenilenir, bağlantı hatasında token korunur (K-81).
- **Neden:** Tek paket yeterli ve web'deki akışla aynı. Kamera izni ve görüntü işleme ileride gerekirse eklenir.

### K-88 · Bildirim bağlantıları mobil ekranlara eşlenir
> **Geçersiz (10.2):** Mobil uygulama kaldırıldı (K-205).

- **Durum:** Raporda yoktu.
- **Karar:** Sunucu bildirim bağlantısını web adresi olarak üretir (`/randevularim`). Mobil bunu kendi rotasına çevirir (`lib/notificationLinks.ts`). Karşılığı olmayan adreste kullanıcı bildirimler ekranında kalır. Sunucu değişmez; danışman adresleri 3.5.3'te eklenir.
- **Neden:** Bildirim kaydına istemciye özel adres yazmak, sunucuyu istemcilerin ekran yapısına bağlardı.

### K-89 · Mobilde veri tazeliği: rozet 60 sn'de bir, ekranlar odakta yenilenir
> **Geçersiz (10.2):** Mobil uygulama kaldırıldı (K-205).

- **Durum:** Raporda yoktu (uçtan uca denemede bulunan hata üzerine genişletildi).
- **Karar:**
  - Okunmamış bildirim sayısı sekme rozetinde gösterilir ("9+" sınırı).
  - Özet uygulama ön plandayken 60 sn'de bir sorgulanır; ön plana dönünce hemen yenilenir (react-query `focusManager` + `AppState`). Arka planda sorgu yapılmaz.
  - Ana sayfa, Randevularım, Belgelerim ve Bildirimler, ekran yeniden odağa gelince (sekme değişimi, bildirimden gelme, geri tuşu) verisini yeniler.
  - Sorgular yalnızca bağlantı hatasında bir kez yeniden denenir; 4xx yeniden denenmez.
- **Neden:** Sekme ekranları bellekte kaldığı için, danışmanın bu arada yaptığı değişiklik (saat önerisi, belge incelemesi) aksi halde görünmüyordu.

### K-90 · Mobil `lib` dosyaları web'den kopyalanır
> **Geçersiz (10.2):** Mobil uygulama kaldırıldı (K-205).

- **Durum:** Raporda yoktu.
- **Karar:** Biçim ve rozet fonksiyonları (`format`, `appointments`, `documents`, `notifications`, `studentHome`) web'deki dosyalardan kopyalanır, başlarında kopya oldukları yazar. Tarayıcıya bağlı olanlar alınmaz. Yalnız mobilde olanlar dosyanın sonunda ayrı işaretlidir (`responseNoteLabel`).
- **Neden:** Ortak paket (monorepo workspace) kurmak bu aşamada mimari değişiklik olurdu. Kopyalar küçük ve iki tarafta da birim testli; Hermes'te `Intl` (tr-TR) doğru çalıştığı için biçimler birebir aynı.

### K-91 · Öğrencinin kendi iptal açıklaması "Açıklamanız" olarak gösterilir
- **Durum:** Raporda yoktu (uçtan uca denemede bulunan hata).
- **Karar:** Sunucu iptal açıklamasını da danışman yanıtıyla aynı alanda (`responseNote`) tutar. Mobil, iptali öğrenci yaptıysa açıklamayı "Açıklamanız", diğer durumlarda "Danışman notu" etiketiyle gösterir. Web'de aynı hata var; düzeltilmesi ayrı bir iş.
- **Neden:** Öğrencinin kendi yazdığı metnin danışmana atfedilmesi yanıltıcıdır.

### K-92 · Mobilde danışmanın yapabildikleri; yönetim ve planlama işleri web'de
> **Geçersiz (10.2):** Mobil uygulama kaldırıldı (K-205).

- **Durum:** Rapor Bölüm 12 ve ilke 6'nın danışman tarafı (kullanıcı kararıyla genişletildi).
- **Karar:**
  - **Mobilde danışman şunları yapar:**
    - panel;
    - öğrenci listesi (arama, durum ve sınıf filtresi);
    - öğrenci detayı (OBS bilgileri, eksik dersler, uyarılar, notlar, randevular, belgeler);
    - görüşme notu ekleme, düzenleme, silme;
    - randevu yönetimi (onay, başka saat önerme, ret, iptal, tamamlandı/gelmedi);
    - belge açma ve inceleme;
    - bildirimler.
  - **Web'de kalanlar:** müsait saat düzenleme, tam transkript, dönem ortalaması grafiği, GANO aralığı filtresi. Mobil ekran bunları yeri geldiğinde "web uygulamasında" diye belirtir.
- **Neden:** Not yazmak, talebe yanıt vermek ve belgeye bakmak görüşme sonrasında telefondan yapılan günlük işlerdir. Haftalık plan ve ayrıntılı inceleme ise büyük ekran ister.

### K-93 · Mobilde tarih girişi paketsiz: hızlı seçim + GG.AA.YYYY
> **Geçersiz (10.2):** Mobil uygulama kaldırıldı (K-205).

- **Durum:** Raporda yoktu (kullanıcı kararı).
- **Karar:**
  - Görüşme tarihi "Bugün / Dün" chip'leriyle, sonraki görüşme tarihi "1 hafta / 2 hafta / 1 ay sonra" ile seçilir ya da "GG.AA.YYYY" olarak yazılır.
  - Takvimde olmayan gün (31.04, artık olmayan yılda 29.02) reddedilir ve alan biçim uyarısı gösterir.
  - Hesaplar UTC ile yapılır; "1 ay sonra" ay sonunu aşmaz.
- **Neden:** Takvim seçici için yerel bir paket gerekirdi. Danışmanın girdiği tarihler çoğunlukla bugüne yakın olduğu için hızlı seçim daha az dokunuşla iş görür.

### K-94 · Danışmanın belgeleri sekme değil gizli ekran; rozetler bildirim özetinden
- **Durum:** Raporda yoktu.
- **Karar:**
  - Danışmanın sekmeleri Ana sayfa, Öğrencilerim, Randevular ve Bildirimler'dir.
  - "Belgeler" (incelenecek / incelenmiş) sekme çubuğunda yoktur; ana sayfadaki "Belgeler" kartından ve "belge yüklendi" bildiriminden açılır. Öğrencinin belgeleri detayında da incelenir.
  - Randevular sekmesinde bekleyen talep sayısı, Bildirimler'de okunmamış sayısı rozet olarak gösterilir. Belgeler kartındaki sayı da aynı özet uç noktasından gelir.
- **Neden:** Alt sekme çubuğunda dört sekme rahat sığar. Belge incelemesi çoğunlukla bir bildirimle ya da öğrencinin detayından başlar.

### K-95 · Başka sekmeye gidişte Stack'in kökü de eklenir
- **Durum:** Raporda yoktu (3.5.3 uçtan uca denemesinde bulunan hata; 3.5.2 ekranlarını da etkiliyordu).
- **Karar:**
  - Uygulama içi gidişler `go(href)` ile yapılır: `router.push(href, { withAnchor: true })`. Bildirimden gidişte de `withAnchor` kullanılır.
  - Stack'li sekmelerin düzeninde `unstable_settings.initialRouteName = 'index'` tanımlıdır.
  - Böylece ana sayfadan ya da bildirimden açılan form/detay geri tuşuyla listeye döner; sekmeye sonra dönüldüğünde eski ekran açık kalmaz.
- **Neden:** expo-router bu ayarı yalnızca `withAnchor` ile uygular. Aksi halde gönderilmiş bir form sekmede açık kalıyor ve yeniden gönderilebiliyordu.

### K-96 · Görüşme notu formu ayrı ekran; kurallar web'le aynı
- **Durum:** Rapor Senaryo 2.
- **Karar:**
  - Not formu öğrenci detayının Stack'inde ayrı bir ekrandır (`[id]/not`). Düzenlemede not, detayda yüklenmiş listeden alınır.
  - Tamamlanan randevudan açılınca tarih, tür ve konu dolu gelir (`?tarih=&tur=&konu=`, yalnızca geçerli değerler).
  - Doğrulama ve istek gövdesi web'deki formun kopyasıdır (`lib/meetingNotes.ts`): özet zorunlu, ileri tarih yok, takip tarihi görüşmeden sonra, ele alınan uyarılar.
  - Silme, sunucunun 24 saatlik kuralına göre görünür (`canDelete`).
- **Neden:** On alanlı form açılır pencereye sığmaz. Kuralların iki istemcide aynı olması, sunucunun reddedeceği bir isteğin baştan önlenmesini sağlar.

### K-97 · Randevu açıklamasının etiketi yazana göre; tek fonksiyon, iki istemci
- **Durum:** 4.1. Web "Taleplerim"de öğrencinin kendi iptal açıklaması "Danışman notu" görünüyordu (mobilde K-91 ile düzeltilmişti).
- **Karar:**
  - `responseNoteLabel(item, viewer)` web'de `lib/appointments.ts`'e taşındı; mobil kopyası aynı imzayla (K-90).
  - Öğrenci görünümü: kendi iptalinde "Açıklamanız", diğerlerinde "Danışman notu". Danışman görünümü: "Öğrencinin açıklaması" / "Notunuz" (web'deki düz "Not:" kalktı).
- **Neden:** Sunucu iptal açıklamasını da danışman yanıtıyla aynı alanda (`responseNote`) tutar; yazanı `cancelledByRole` belirler. Kuralın tek yerde olması iki istemcinin ayrışmasını önler.

### K-98 · Demo bildirimleri demo kayıtlarından üretilir
- **Durum:** 4.1. Demo bildirimleri sabit tarih kullanıyordu ("27 Kas 14:40"), randevu ise müsait dilimden seçiliyordu (25 Kas); danışmana var olmayan randevuları anlatan bildirimler gidiyordu.
- **Karar:** `DemoNotificationSeeder` randevu ve belge seed'inden sonra çalışır, bekleyen talepleri, öneriyi, onaylı randevuyu ve belge durumlarını veritabanından okur. Metinler gerçek akıştaki `NotificationTexts` fonksiyonlarıyla yazılır; serbest açıklama ve notlar bildirime girmez. Kaynak kaydı olmayan bildirim eklenmez ("önerdiğiniz saat kabul edildi" kaldırıldı).
- **Neden:** Demo, sunumda gerçek akışın birebir örneği olmalı; aynı metin fonksiyonları biçimin de aynı kalmasını sağlar. Seed yalnızca geliştirme kodu olduğundan otomatik test yazılmadı; uçtan uca veritabanında doğrulandı.

### K-99 · Yetki testlerinde 403'ün nedeni yalnızca yetki olmalı
- **Durum:** 4.1. Başka danışmanın randevusunda yalnızca "onayla" deneniyordu; öğrencinin başka öğrencinin eksik ders ilerlemesini açması hiç denenmiyordu.
- **Karar:** `Other_advisor_cannot_act_on_appointment` her işlemi (ret, öneri, iptal, tamamlandı, gelmedi), gerçek danışman için geçerli olacağı durumda ve geçerli gövdeyle dener; 403'ten sonra durumun, notun değişmediği ve bildirim üretilmediği de doğrulanır. Müfredat ilerlemesi testine ikinci bir öğrenci eklendi.
- **Neden:** Geçersiz durum ya da eksik gövdeyle alınan 403/409/400, yetki denetimi silinse de geçebilir. Mutasyonla doğrulandı: "erişim yalnızca onayda denetlenir" hatası yeni testte 5 işlemin hepsinde yakalandı.

### K-100 · Bildirim listesi yenilenince rozet de yenilenir
- **Durum:** 4.1 mobil denemesi. Bildirimler ekranı "Okunmamış (5)" gösterirken sekme rozeti "4"te kalıyordu; özet yalnızca 60 sn'de bir sorgulandığı için (K-65, K-89).
- **Karar:** `useSyncSummaryWithList(dataUpdatedAt)`: liste her yeni veri aldığında `['notifications','summary']` geçersiz kılınır. Web'de bildirimler sayfası ve zil menüsü, mobilde bildirimler ekranı kullanır.
- **Neden:** Kullanıcının aynı anda gördüğü iki sayı çelişmemeli. Periyodik sorgu kararı değişmedi; yalnızca liste açıldığında bir özet isteği eklenir.

### K-101 · Senaryoların uçtan uca denenmesi: API betiği + web + mobil, sonuç belgesi
- **Durum:** 4.1, rapor Bölüm 7.
- **Karar:**
  - Senaryo 1–6, boş bir deneme veritabanında üç katmanda denendi: rol hesaplarıyla API betiği (57 kontrol), headless Edge ile web (1440 ve 390 px), emülatörde mobil. Senaryo 7 4.2'ye kaldı.
  - Sonuçlar ve seçilmiş ekran görüntüleri sunum için `docs/senaryolar.md` ve `docs/senaryolar/`'da. Deneme betikleri repoya alınmadı.
- **Neden:** Birim ve entegrasyon testleri kuralları korur, ama ekranların birlikte doğru akışı ancak uçtan uca görülür. Belge, sunumda "şunları denedik" kanıtıdır.

### K-102 · Gece görevi: paketsiz BackgroundService, her gece 02:00 (İstanbul)
- **Durum:** Rapor 8.6 adım 1, Senaryo 7.
- **Karar:** `ObisNightlySyncService` (.NET `BackgroundService`) her gün `Obis:NightlySync:Time`'da (uygulamanın saat dilimi, varsayılan 02:00) senkronizasyonu çalıştırır, ardından eski bildirimleri temizler. Sonraki çalışma `SyncSchedule.NextRunUtc` ile hesaplanır (saat tam geçtiyse ertesi gün). Geliştirmede ve testlerde kapalıdır (`Enabled: false`); geliştirmedeki açılış senkronizasyonu (`Startup`) olduğu gibi kalır. Her çalışma `SyncRuns`'a tetikleyeniyle (`Startup` / `Scheduled` / `Manual`) yazılır.
- **Neden:** Günde bir kez çalışan tek iş için Hangfire/Quartz gibi bir paket gereksiz bağımlılık olurdu. Gece 02:00 kullanıcı trafiğinin en az olduğu saat.

### K-103 · Tek çalışma kilidi bellek içinde; "Şimdi çalıştır" 202 / 409
- **Durum:** 4.2, sistem yöneticisi ekranı.
- **Karar:** `ObisSyncRunner` (singleton) gece görevi ve elle çalıştırma için ortak `SemaphoreSlim` kilidi tutar. Elle çalıştırma arka planda başlar ve hemen 202 döner; zaten çalışıyorsa 409. Gece görevi kilit boşalana kadar bekler. Elle başlatma audit'e `SyncTriggered` olarak yazılır, kimin başlattığı (`TriggeredByUserId`) çalışma kaydında tutulur.
- **Neden:** İki senkronizasyonun aynı anda yazması veriyi bozabilir. Uygulama tek sunucuda çalıştığı için bellek içi kilit yeterli; birden çok sunucuya geçilirse veritabanı kilidi gerekir ("Sonraki adımlar"a yazıldı). Senkronizasyon dakikalar sürebileceği için HTTP isteği beklemez.

### K-104 · Veri yazmadan önce doğrulanır; mesajlar kişi bilgisi içermez
- **Durum:** Rapor 8.6 adım 4.
- **Karar:** `ObisSnapshotValidator` transaction'dan önce zorunlu alanları, tekrar eden kayıtları (harf duyarsız), aralıkları (sınıf 1–7, GANO 0–4, AKTS ve devamsızlık ≥ 0, dönem başlangıcı < bitişi, e-posta biçimi) ve kayıtlar arası referansları denetler. Hata varsa çalışma başarısız sayılır, hiçbir tabloya yazılmaz. Mesajlar kural başına kayıt sayısı söyler ("Öğrenci: 2 kayıtta sınıf 1–7 dışında"), öğrenci numarası veya ad içermez. Sınırı aşan devamsızlık geçerli veridir. Öğrenci numarasının biçimi (yalnızca rakam vb.) denetlenmez.
- **Neden:** Hatalı bir dosya ya da yarım bir aktarım geçerli veriyi ezmemeli. Hata mesajları sistem yöneticisinin ekranında görünür ve sistem yöneticisi öğrenci verisi görmez (CLAUDE.md, rol kuralları). OBİS'in numara biçimi bilinmediği için o kural yanlış bir varsayımla bütün senkronizasyonu durdurabilirdi.

### K-105 · Sistem yöneticisi bildirimi rol kutusunda; hata ayrıntısı bildirime girmez
- **Durum:** Rapor 8.6 adım 8, K-66'nın tamamlanması.
- **Karar:** `Notifications.RecipientRole` eklendi; öğrenci, danışman ve rol alıcılarından tam olarak biri dolu olur (check constraint). Senkronizasyon hatası `RecipientRole = SystemAdmin` ile, çalışma kaydıyla aynı kayıtta oluşturulur; tüm sistem yöneticileri ortak görür ve okundu bilgisi ortaktır. Okunmamış hata bildirimi varken yeni hata yeni bildirim açmaz, sayacı artırır ("3 çalışma üst üste başarısız"; veritabanında `UX_Notifications_OpenRoleGroup` ile de garanti). Metin yalnızca zamanı ve "mevcut veri korundu" bilgisini taşır; hata mesajı yalnızca senkronizasyon ekranında görünür. Diğer roller rol kutusunu göremez, okundu işaretleyemez.
- **Neden:** Sistem yöneticisinin öğrenci ya da danışman gibi bir kişi kaydı yoktur; genelde tek teknik sorumlu olduğu için ortak kutu yeterli ve basit. Hata mesajı bağlantı ayrıntısı içerebilir (K-68 ile aynı ilke). Her gece tekrarlayan bir hata zili doldurmamalı.

### K-106 · Okunmuş bildirimler 90 gün sonra silinir
- **Durum:** K-65'te 4.2'ye bırakılmıştı.
- **Karar:** Gece görevinden sonra `ReadAt` değeri `Notifications:RetentionDays` (90) günden eski olan bildirimler silinir; okunmamışlar hiç silinmez. Silme hatası senkronizasyonu etkilemez, ertesi gece yeniden denenir.
- **Neden:** Bildirimler türetilmiş kayıtlardır (asıl işlem randevu, belge vb. tablolarında durur); süresiz saklamak hem tabloyu büyütür hem de gereğinden fazla kişisel veri tutmak olur (KVKK, en az veri).

### K-107 · Kabul betiği repoda; yalnızca yeni demo veritabanında
- **Durum:** 4.1'de denemeler için yazılan API betiği, 4.3'te repoya alındı (kullanıcı kararı).
- **Karar:** `tools/kabul-testi/senaryolar.py` Senaryo 1–7'yi çalışan API'ye karşı demo hesaplarla yürütür (56 kontrol; çıkış kodu 0/1). Yalnızca Python standart kütüphanesi; projeye bağımlılık eklemez ve isteğe bağlıdır. Veriyi değiştirdiği için yalnızca yeni kurulmuş demo veritabanında çalıştırılır. Veritabanına doğrudan bakan (audit) kontroller yoktur; onları entegrasyon testleri kapsar. Test belgeleri bellekte üretilir.
- **Neden:** Senaryoların uçtan uca doğrulanması tekrar edilebilir olmalı (sunumda ve sonraki geliştirmelerde). xUnit'e taşımak, gerçek sunucuya karşı çalışan bir kabul testinin amacını değiştirirdi.

### K-108 · Belgelerin yapısı
- **Durum:** 4.3.
- **Karar:** Kök `README.md` geliştiriciye (özellikler, ilkeler, mimari, kurulum, testler, yapılandırma, sorun giderme); `docs/yayina-alma.md` üretim ortamına ve gerçek OBİS'e geçişe; `docs/sunum.md` canlı demo akışına ve olası sorulara; `docs/senaryolar.md` uçtan uca deneme kanıtlarına. Alt klasör README'leri kısa ve köke bağlanır. Slayt destesi repoda değil, claude.ai'dedir (.pptx/PDF indirilebilir).
- **Neden:** Okuyucuya göre ayrılan belgeler kısa kalır; kurulum ve demo adımları tek yerde güncellenir.

### K-109 · Açık eksik: üretimde kullanıcı hesaplarının açılması (→ K-116 ile çözüldü)
- **Durum:** 4.3'teki belge çalışmasında fark edildi.
- **Karar:** Kod yazılmadı. Eksik `docs/yayina-alma.md`, sunum ve "Sonraki adımlar" tablosunda açıkça yazıldı. Canlıya geçmeden önce ya kurumsal giriş (öğrenci ve danışman hesapları OBİS kaydıyla eşleşerek ilk girişte oluşur) ya da sistem yöneticisi için hesap açma / toplu hesap oluşturma gerekir.
- **Neden:** Hesaplar bugün yalnızca demo verisiyle oluşuyor; SSO'nun biçimi Bilgi İşlem'den gelmeden kalıcı bir hesap akışı tasarlamak iki kez iş yapmak olabilir. Eksikliği gizlemek yerine görünür kılmak tercih edildi.

### K-110 · OBİS ayrı bir sahte servisten HTTP ile okunur; testler uygulama içi kaynağı kullanır
- **Durum:** 5.1, hoca gereksinimi ("OBİS'i taklit eden ayrı bir sahte API kur"). K-2'nin devamı.
- **Karar:** Yeni `OgrenciDanismanlik.ObisMock` projesi okulun web servisini taklit eder; uygulama `HttpObisDataSource` ile ondan çeker (`Obis:Source = Http`, geliştirme varsayılanı). Mock veriyi mevcut `FakeObisDataSource.Generate` ile üretir; uygulama içi `Fake` kaynağı kalır ve testlerde kullanılır. Bir entegrasyon testi iki yolun aynı veriyi verdiğini doğrular. Mock'un JSON sözleşmesi kendi kayıtlarıyla tanımlıdır, uygulamanın tipleri paylaşılmaz.
- **Neden:** Gerçek servise geçişte değişecek tek yer `HttpObisDataSource` olsun. Testlerin ayrı bir servisin çalışmasına bağlı olmaması hızlı ve güvenilir kalmalarını sağlar. Tek veri üreticisi, iki yolun birbirinden kopmasını önler. Sahte veri üreticisini ayrı bir kütüphaneye taşımak daha temiz olurdu ama bir proje daha eklemek bu ölçekte gereksiz bulundu.

### K-111 · Mock uçları: istenen dördü + bölüm öğrencileri + geçici ders uçları
- **Durum:** 5.1.
- **Karar:** İstenen uçlar (bölüme göre danışmanlar, sicile göre öğrenciler, kimlik doğrulama, akademik durum) yanında `GET /api/departments/{code}` (ad, fakülte, başkan) ve `GET /api/departments/{code}/students` eklendi. Ders, dönem ve not verisi `/api/legacy/...` altında geçici olarak sunulur. Kimlik doğrulama yalnızca `{ valid }` döner; şifre sabit süreli karşılaştırılır ve hiçbir yere yazılmaz. İsteğe bağlı `X-Api-Key`.
- **Neden:** Danışmanı henüz atanmamış yeni kayıtlar danışman ucundan görünmez (Senaryo 5). Ders verisi gelmezse senkronizasyon mevcut ders kayıtlarını silerdi ve kapsam dışı ekranlar kaldırılana kadar (5.9) var olan özellikler bozulurdu.

### K-112 · Bölüm kodu 6 haneli ve ayarlarda tanımlı; e-posta alan adları senkronizasyonda denetlenir
- **Durum:** 5.1, hoca gereksinimi ("bölüm kodu sistemde tanımlı olmalı", e-posta biçimleri).
- **Karar:** `Obis:DepartmentCodes` hangi bölümlerin çekileceğini belirler (`331100`). Doğrulayıcı 6 rakam dışındaki kodu reddeder. `Obis:StaffEmailDomain` / `StudentEmailDomain` tanımlıysa danışman e-postası `@selcuk.edu.tr`, öğrenci e-postası tam olarak `ogrencino@ogr.selcuk.edu.tr` olmalıdır; tanımlı değilse yalnızca biçim denetlenir. Mevcut `BM` kaydı migration'da yerinde `331100`'e çevrildi.
- **Neden:** Giriş (5.2) e-postaya dayanacağı için biçim veri girişinde garanti edilmeli. Kodu yerinde çevirmek, bölüm yetkilisinin, uyarı ayarlarının ve müfredatın bağlı olduğu kaydı korur; aksi halde senkronizasyon yeni bir bölüm açardı.

### K-113 · Öğrenci durumları genişledi; "mezun olabilir" ayrı işaret
- **Durum:** 5.1, kullanıcı kararı (açık soru).
- **Karar:** `StudentStatus`'a Erasmus, Farabi, Mevlana, TransferredOut (yatay geçiş), DisciplinarySuspension eklendi (metin olarak saklanır, sütun 30 karakter). Ayrı alanlar: `CanGraduate`, `EducationType` (I./II. öğretim), `HasDisciplinaryPenalty`, `ExceedsNormalDuration` (son ikisi burs ön elemesi için). Arayüzde "İlişiği kesildi" etiketi hocanın ifadesiyle "Kaydı silindi" oldu.
- **Neden:** Kullanıcı listeyi bu şekilde belirledi. "Mezun olabilir"i durum yapmak, örneğin Erasmus'taki bir öğrencinin bu bilgisini kaybettirirdi.

### K-114 · Bölümden ayrılan öğrencinin danışman ataması kapanır; değişimdeki öğrenci danışmanını korur
- **Durum:** 5.1'de canlı veriyle denerken fark edilen eksik (K-22'nin tamamlanması).
- **Karar:** Senkronizasyon, OBİS'te durumu mezun / kaydı silinmiş / yatay geçiş olan öğrencinin aktif atamasını kapatır; elle yapılmış atama da kapanır. Dondurmuş, Erasmus, Farabi, Mevlana ve uzaklaştırmadaki öğrenciye danışman atanabilir ve ataması korunur (`AdvisorAssignmentRules.IsEnrolledStatus`).
- **Neden:** Önceden yalnızca OBİS'ten tamamen kalkan öğrencinin ataması kapanıyordu; OBİS'te kalıp durumu değişen öğrenci danışmanın listesinde kalıyordu. Değişim programındaki ve cezalı öğrenci hâlâ bölümün öğrencisidir ve döndüğünde danışmana ihtiyaç duyar.

### K-115 · Bölüm başkanı OBİS'ten gelen bir danışmandır
- **Durum:** 5.1, kullanıcı kararı.
- **Karar:** Bölüm ucu `headStaffCode` döner; `Departments.HeadAdvisorId` senkronizasyonla yazılır ve OBİS'te boş gelirse boşaltılır. Başkan o bölümün danışmanı olmalıdır (doğrulayıcı). Başkanın girişte bölüm yetkilisi rolünü alması 5.2'de yapılacak; o zamana kadar mevcut `bolum.admin` demo hesabı çalışır.
- **Neden:** Hoca "danışman ve bölüm başkanı @selcuk.edu.tr ile girer, rol yerel veriden okunur" diyor; başkanı OBİS'ten almak, başkan değiştiğinde elle hesap düzenlemeyi gereksiz kılar.

### K-116 · Şifreyi OBİS doğrular, uygulama saklamaz; hesap ilk girişte açılır
- **Durum:** 5.2, hoca gereksinimi. K-5, K-7 ve K-109'un yerine geçer.
- **Karar:** Giriş kurumsal e-posta + şifreyle yapılır; şifre `IObisAuthenticator` ile OBİS'in doğrulama ucuna gönderilir (yalnızca doğru/yanlış). Uygulamada şifre özeti yoktur: mevcut özetler migration'la silindi, şifre değiştirme ve yönetici sıfırlaması kaldırıldı. Hesap (AppUser) ilk girişte şifresiz açılır; eski hesaplar öğrenci/danışman bağlantısından bulunup kullanıcı adı e-postaya çevrilir. Identity yalnızca hesap, rol ve kilitlenme sayacı için kalır.
- **Neden:** Hoca "uygulama şifre saklamaz" diyor; şifreyi saklamayan sistem sızıntıda şifre kaybetmez. Hesabın ilk girişte açılması, üretimde hesap açma eksikliğini (K-109) ayrı bir ekran yazmadan kapatır. Bağlantıdan eşleştirme, KVKK onayı ve işlem kaydı geçmişini korur.

### K-117 · Önce yerel veri, sonra OBİS; kilit uygulamada; OBİS kapalıysa 503
- **Durum:** 5.2.
- **Karar:** E-posta biçimi (personel `@selcuk.edu.tr`, öğrenci `rakam@ogr.selcuk.edu.tr`, alan adı tam eşitlik) ve yerel kayıt eşleşmesi OBİS'e sormadan önce denetlenir; eşleşmeyen e-posta için OBİS'e istek gitmez ve hesap açılmaz. 5 hatalı denemede 15 dakika kilit (kilitliyken OBİS'e sorulmaz). OBİS'e ulaşılamazsa 503 ve "servise ulaşılamıyor" mesajı; bu, hatalı deneme sayılmaz.
- **Neden:** Uygulama, OBİS'e karşı şifre denemesi için bir köprü olmamalı. Kullanıcıya "şifre yanlış" demek servis kesintisinde yanıltıcı olur ve gereksiz kilitlenmeye yol açar.

### K-118 · Roller yerel veriden her seferinde hesaplanır; token'da tek aktif rol
- **Durum:** 5.2, hoca gereksinimi ("rol, senkronize edilmiş yerel veriden okunur"), kullanıcı kararı (rol seçimi).
- **Karar:** Roller her girişte, token yenilemede ve KVKK onayında yerel veriden hesaplanır: öğrenci, danışman, danışman + bölüm başkanı (`Departments.HeadAdvisorId`), sistem yöneticisi (`Auth:SystemAdminEmails`). Token'a yalnızca aktif rol ve o role ait kimlik yazılır (danışman Id'si yalnızca danışman görünümünde, bölüm Id'si yalnızca bölüm başkanı görünümünde). Bölüm başkanı `POST /api/auth/switch-role` ile görünüm değiştirir; aktif rol refresh token kaydında tutulur, yenilemede korunur, kullanıcı rolü kaybettiyse varsayılana düşer.
- **Neden:** OBİS'te başkan değişince veya öğrenci ayrılınca yetki en geç bir sonraki token yenilemesinde (15 dk) düşmeli. Tek aktif rol, mevcut yetki kurallarının (`StudentAccessPolicy` vb.) değişmeden çalışmasını sağlar; iki rolü birleştirmek her serviste ayrı hesap gerektirirdi.

### K-119 · Kaydı silinmiş ve yatay geçişle ayrılmış öğrenci giriş yapamaz
- **Durum:** 5.2, kullanıcı kararı.
- **Karar:** OBİS'te pasif (kalkmış) kayıtlara ek olarak `Withdrawn` ve `TransferredOut` durumundaki öğrenci 403 alır. Mezun, dondurmuş, değişim programındaki ve uzaklaştırmadaki öğrenci girebilir.
- **Neden:** Bölümle ilişkisi biten öğrencinin danışmanlık sistemine erişimi kalmamalı (en az yetki). Mezun öğrenci belge veya geçmiş notlarına bakmak isteyebilir.

### K-120 · Testlerde token doğrudan üretilir; giriş akışı ayrı sınanır
- **Durum:** 5.2.
- **Karar:** Yetki testleri `TestUsers.ClientForAsync` ile hesaptaki rol ve kimliklerden doğrudan access token üretir. Giriş akışı `AuthTests` ve `WebCookieAuthTests`'te OBİS kayıtlarıyla (bölüm, danışman, başkan, öğrenci) ve uygulama içi sahte doğrulamayla (`Obis:Fake:Password`) uçtan uca sınanır; OBİS'e sorulmadığını ve servis kesintisini sınamak için doğrulayıcı test içinde değiştirilir.
- **Neden:** Yetki testlerinin konusu giriş değil; her biri için OBİS kaydı ve e-posta kurmak yüzlerce satır gereksiz değişiklik olurdu. Giriş kuralları kendi testlerinde ayrıntılı sınanıyor.

### K-121 · Bölüm başkanı danışmanın gördüğü her şeyi salt okunur görür
- **Durum:** 5.3 (hoca gereksinimi; önceki "yalnızca temel liste" kuralının yerine).
- **Karar:** `StudentAccessPolicy` bölüm yetkilisine kendi bölümündeki her öğrencinin detayını açar; başka bölüm 403 ve audit. Görüşme notları, uyarılar, danışman geçmişi, randevular ve belgeler (yalnızca `studentId` ile) okunabilir; yazma işlemleri (not, belge inceleme, randevu) servislerde rolle ayrıca reddedilir ve yanıt bayrakları (`CanCreate`, `CanEdit`, `CanReview` …) false döner. Bölüm başkanı danışman görünümünde yalnızca kendi aktif öğrencilerini görür.
- **Neden:** Hoca, bölüm başkanının danışmanın gördüğü her şeyi görmesini istedi; arkadaşın projesinde başkanın notları görememesi bilinen hata. Belgeler ve randevular kullanıcı onayıyla eklendi. Bölüm genelinde belge/randevu kuyruğu açılmadı; yalnızca öğrenci detayından erişilir (en az yetki).

### K-122 · Öğrenim durumu filtresi "takip" filtresinden ayrı
- **Durum:** 5.3.
- **Karar:** Öğrenci listesine `obisStatus` (OBİS `StudentStatus`) ve `canGraduate` parametreleri eklendi; mevcut `status` (attention/normal) olduğu gibi kaldı. Web'de iki filtre "Öğrenim durumu (OBS)" ve "Takip" adıyla ayrıldı; takip filtresinin adres anahtarı (`durum`) değiştirilmedi. "Mezun olabilir" durum değil ayrı işaret olduğu için (K-111) ayrı filtredir ve durumla birlikte kullanılabilir.
- **Neden:** "Kim hangi durumda" sorusu OBİS'in gerçek verisiyle cevaplanmalı; uyarı tabanlı "dikkat" ile karışmamalı. Parametre adını korumak mobil ve bildirim bağlantılarını bozmadı.

### K-123 · Notta yazarın unvanı ve adı kopyalanır
- **Durum:** 5.3 (migration `AddMeetingNoteAuthorSnapshot`, kullanıcı onaylı).
- **Karar:** `MeetingNote.AuthorTitle` ve `AuthorFullName` not yazılırken danışmandan kopyalanır ve ekranda bu kopya gösterilir; `AdvisorId` yetki için kalır. Mevcut notlar migration'da danışmanın bugünkü bilgileriyle dolduruldu. Web'de her notta "Yazan: …" (önceki danışmanınkilerde "Önceki danışman: …") gösterilir.
- **Neden:** Hoca, danışman ayrılsa bile notun kimin tarafından yazıldığının kaybolmamasını istedi. Normalize şemadan bilinçli bir sapma: değer "notun yazıldığı andaki" unvandır, sonradan değişen unvan eski notları değiştirmemeli.

### K-124 · Not düzenleme/silme kuralı değişmedi; danışman geçmişi danışmana açıldı
- **Durum:** 5.3 (kullanıcı kararı).
- **Karar:** Notu yalnızca yazan danışman, öğrencinin hâlâ aktif danışmanıyken düzenler; silme ilk 24 saatle sınırlı kalır. Danışman geçmişi uç noktası danışmana da açıldı (yalnızca aktif öğrencisi) ve öğrenci detayına "Danışman geçmişi" kartı eklendi.
- **Neden:** Mevcut kural hocanın "yalnızca yazan düzenler/siler" maddesini sağlıyor, yalnızca daha sıkı. Hoca danışman geçmişini danışmanın gördükleri arasında saydı.

### K-125 · Bilgi formu kişisel ve sağlık verisi tutar; ilke 4 daraltıldı, TC kimlik no yine yok
- **Durum:** 5.4 (kullanıcı kararı: "formun tamamı", TC hariç).
- **Karar:** Bilgi formu hocanın 4. maddesindeki bölümlerin tamamını tutar: kişisel bilgiler, iletişim ve adres, sağlık ve özel durumlar, anne-baba, aile ve ekonomik durum. Alan listesi Hadim MYO formuna göre değil, gereksinim belgesine ve 5.7–5.8'in ihtiyaçlarına göre çıkarıldı. TC kimlik no tutulmaz. CLAUDE.md ilke 4, "amaçla sınırlı, açık rızayla, yalnızca öğrenci + aktif danışman + bölüm başkanı" olarak güncellendi.
- **Neden:** Burs puanlaması ve filtreler bu verileri gerektiriyor. TC hiçbir hesapta ya da filtrede kullanılmıyor; en riskli alan olduğu için dışarıda kaldı.

### K-126 · Formun KVKK onayı hesap onayına eklendi (metin 2.0)
- **Durum:** 5.4 (kullanıcı kararı).
- **Karar:** Ayrı bir onay adımı açılmadı. Hesap kurulumundaki aydınlatma metnine bilgi formu bölümü ve açık rıza maddesi eklendi, sürüm 1.0 → 2.0 yapıldı. Mevcut hesap kapısı her kullanıcıdan bir sonraki girişte yeniden onay ister; onay verilmeden form uçları dahil hiçbir uca erişilemez.
- **Neden:** Yeni tablo ya da akış gerekmedi. Sürüm mekanizması zaten "metin değişince herkes yeniden onaylar" kuralını uyguluyor.

### K-127 · Form: tek tablo, sınıf düzeyinde audit maskesi, alan bazında hatalar
- **Durum:** 5.4 (migration `AddStudentInfoForm`, kullanıcı onaylı).
- **Karar:**
  - **Şema:** `StudentInfoForms` tablosunun birincil anahtarı `StudentId`'dir; her öğrencinin tek formu olur. Anne ve baba bilgileri `Mother*`/`Father*` önekli sütunlardadır. İller plaka kodu (1–81) olarak saklanır; il listesi kodda durur ve `GET /api/reference/provinces` ucuyla sunulur.
  - **Gelir hassasiyeti:** Gelir alanları (12,2) hassasiyetindedir. Varsayılan (3,2) GANO içindir.
  - **İşlem kaydı:** `[AuditMasked]` artık sınıfa da uygulanabiliyor. Bilgi formunun değişiklik kayıtlarında değerler değil, yalnızca hangi alanın değiştiği tutulur. Her görüntüleme "StudentViewed / Bilgi formu" olarak kaydedilir.
  - **Hata yanıtı:** `ServiceResult` isteğe bağlı `FieldErrors` taşır; API bunları ProblemDetails içinde `errors` (alan → mesaj) olarak döner. Web ve mobil bu hataları ilgili alanın altında gösterir.
  - **Zorunlu alanlar:** Puanlamada kullanılanlar zorunludur: barınma, evet/hayır soruları, anne-babanın hayatta olup olmadığı, ikisi de hayattaysa birliktelikleri, hane kişi sayısı ve geliri, ailenin evi, kardeş sayıları, çalışma durumu ve doğruluk beyanı.
  - **Tutarlılık:** Vefat eden ebeveynin telefonu ve geliri, yok denilen engelin oranı gibi geçersiz kalan alanlar sunucuda temizlenir.
- **Neden:** Form özel nitelikli veri içerdiği için işlem kayıtları bu verinin ikinci bir kopyası olmamalı. Uzun bir formda tek satırlık hata mesajı kullanılamaz.

### K-128 · Mobilde form: yeni paket yok, sekme yerine ana sayfa kartı
> **Geçersiz (10.2):** Mobil uygulama kaldırıldı (K-205).

- **Durum:** 5.4.
- **Karar:**
  - **Erişim:** Öğrenci formu mobilde de doldurur. Ekran sekme çubuğunda değil, gizli rotada (`/ogrenci/bilgi-formu`) durur ve ana sayfadaki "Bilgi formum" kartından açılır.
  - **Seçim alanları:** Açılır liste paketi eklenmedi; seçimler mevcut çiplerle, il seçimi aramalı bir pencereyle yapılır.
  - **Danışman görünümü:** Danışman, öğrenci detayında formu salt okunur görür; bölümler kapalı başlar.
- **Neden:** Mobil kısıtları ve paket ekleme kuralı. Sağlık bilgisi ekranda ancak açıkça istenince görünür.

### K-129 · Burs satırları formdan ayrı kaydedilir
- **Durum:** 5.5 (kullanıcı kararı; migration `AddStudentScholarships`, onaylı).
- **Karar:** Her burs `StudentScholarships` tablosunda ayrı bir satırdır ve `POST`/`DELETE /api/student/scholarships` ile hemen kaydedilir. Bilgi formunun kaydı satırlara dokunmaz. KYK Bursu ile KYK Öğrenim Kredisi aynı anda bulunamaz; kural hem serviste hem koşullu tekil indeksle veritabanında uygulanır.
- **Neden:** Hoca, form yeniden kaydedilince satırların kaybolmamasını istedi; referans projede tam bu hata vardı. Satırlar formun gövdesinde hiç taşınmadığı için kaybolamazlar.

### K-130 · "Diğer" bursların türü ve "burs alıyor mu" sorusu
- **Durum:** 5.5 (kullanıcı kararı).
- **Karar:** "Diğer" satırlarında öğrenci burs (karşılıksız) ya da kredi (geri ödemeli) seçer (`IsRepayable`). KYK'da tür seçilen seçenekten gelir. Forma zorunlu "Burs veya kredi alıyor musunuz?" sorusu (`ReceivesScholarship`) eklendi: "Evet" ise en az bir satır, "Hayır" ise hiç satır olmamalıdır (form kaydında denetlenir).
- **Neden:** Burs puanlamasının E kategorisi karşılıksız burs ile krediyi ayırıyor. Açık soru, "hiç girmemiş" ile "almıyor" durumlarını birbirinden ayırır.

### K-131 · Fotoğraf korumalı uçlardan sunulur
- **Durum:** 5.6 (migration `AddStudentPhotos`, kullanıcı onaylı; KVKK metni 2.1).
- **Karar:** Fotoğraf belgelerle aynı korumalı depoda tutulur ve hiçbir statik adresten sunulmaz. Yalnızca öğrencinin kendisi (`/api/student/photo`), aktif danışmanı ve bölüm başkanı (`/api/students/{id}/photo`) görür; danışman ve başkan görüntülemesi kayda geçer, yanıtlar `private, no-store` başlığıyla döner. Tür dosya içeriğinden denetlenir (JPG/PNG), boyut en fazla 2 MB. Web'de fotoğraf yetkili istekle indirilip `blob:` adresiyle, mobilde uygulama önbelleğine indirilip gösterilir. KVKK metnine fotoğraf eklendi (2.1, herkes yeniden onaylar).
- **Neden:** Hocanın KVKK şartı. Access token yalnızca bellekte olduğu için `<img src>` ile doğrudan istek atılamaz; adresin tahmin edilmesi de bir işe yaramaz.

### K-132 · Kamera: web'de tarayıcı API'si, mobilde expo-image-picker
> **Mobil kısmı geçersiz (10.2):** Mobil uygulama kaldırıldı (K-205); web kısmı geçerli.

- **Durum:** 5.6 (yeni paket kullanıcı onaylı).
- **Karar:** Web'de kamera `getUserMedia` ile açılır, görüntü en fazla 800 px'e küçültülüp JPEG'e çevrilir; paket eklenmedi. Mobilde `expo-image-picker` ile galeri ve kamera kullanılır, fotoğraf 3:4 oranında kırpılır; izin metinleri Türkçe, mikrofon izni istenmez. Fotoğraf formun "Kaydet"inden bağımsız, seçildiği anda yüklenir.
- **Neden:** Expo'nun resmi paketi kamerayı ve galeriyi tek API'de, izin yönetimiyle birlikte veriyor. Web'de tarayıcının kendi API'si yeterli.

### K-133 · Burs puanlaması: formun yorumu ve hesaplama yeri
- **Durum:** 5.7 (kullanıcı kararları; migration `AddScholarshipScoringSettings`, onaylı).
- **Karar:** Puanlama hocanın "Genel Burs Değerlendirme Formu"na göredir (100 puan). Formun yoruma açık noktaları şöyle karara bağlandı:
  - B (aile) ve C (barınma) kategorilerindeki koşullar toplanır ve kategori üst sınırında kesilir.
  - E (öğrencinin geliri) kategorisinde birden fazla koşul tutarsa en düşük puan alınır.
  - Ön eleme yalnızca uyarıdır, öğrenciyi elemez; gayrimenkul sayısına oturulan ev dahildir.
  - Öncelikli gruplar ek puan alır (başlangıç +20); toplam 100'de kesilir.
  - Yemek bursu eşiği 60'tır; "ihtiyacı var" için toplamın eşiğin üstünde olması gerekir.

  Puan saklanmaz, her istekte hesaplanır. Öğrenci kendi puanını görmez.
- **Neden:** Hocanın açık soruları kullanıcıya soruldu. Puanın saklanmaması, ayar ya da form değişince eski puanın ekranda kalmasını önler; bölümde birkaç yüz öğrenci olduğu için hesap ucuzdur.

### K-134 · Puanlama ayarları bölüm başına, her ayar ayrı sütun; asgari ücret boş başlar
- **Durum:** 5.7.
- **Karar:**
  - **Saklama:** `ScholarshipScoringSettings` tablosunda bölüm başına bir satır var, 43 adlandırılmış sütunla. Satır yoksa formun varsayılanları geçerlidir.
  - **Üretim:** Entity ve eşleme kodu, `ScholarshipScoringConfig`'ten betikle üretildi.
  - **Doğrulama:** Sunucu ayarları alan bazında denetler: dilimler artan sırada, puanlar kategorinin üst sınırını aşmaz, GANO sınırları artan sırada ve 0–4 arasında.
  - **Asgari ücret:** Net asgari ücretin kodda varsayılanı yok. Bölüm başkanı girene kadar gelir kategorisi ve toplam puan hesaplanmaz, nedeni ekranda yazar.
- **Neden:** Hocanın maddesi: "her şey değiştirilebilir olmalı, asgari ücret TL olarak sabit yazılmamalı". Güncel asgari ücreti tahmin etmek yerine bölüm başkanına bırakıldı.

### K-135 · Liste ve Excel aynı filtre kodunu kullanır; puan tek noktada hesaplanır
- **Durum:** 5.8.
- **Karar:** Öğrenci listesinin filtrelemesi tek bir metotta (`StudentQueryService.FilterAsync`). Liste (sayfalı) ve Excel (sayfasız) aynı metodu ve aynı sırayı kullanır. Burs puanı `IScholarshipScoreCalculator`'da hesaplanır; öğrenci detayı, liste sütunu, puan filtreleri ve Excel aynı sonucu verir. Puan filtreleri, veritabanı filtrelerinden sonra kalan öğrencilerde bellekte uygulanır. Formu olmayan öğrenci form ve puan filtrelerine girmez; "burs almayanlar" formu doldurmuş ve burs satırı olmayan öğrencilerdir.
- **Neden:** Hocanın maddesi: "Excel'deki satırlar ekrandaki filtreli listeyle aynı olmalı". İki ayrı sorgu er geç birbirinden ayrılırdı.

### K-136 · Excel: ClosedXML, kişisel veri en aza indirilir, dışa aktarma kayda geçer
- **Durum:** 5.8 (kullanıcı kararları; yeni paket ClosedXML 0.105.1, onaylı).
- **Karar:** Excel dosyası Infrastructure'da ClosedXML ile üretilir (Application yalnızca `IStudentListExcelWriter` arayüzünü bilir).
  - **İçerik:** Liste sütunları ve filtre alanları; telefon, adres ve sağlık açıklamaları yok. Dosyada bir KVKK uyarısı sayfası var.
  - **Yetki:** Danışman yalnızca kendi öğrencilerini, bölüm başkanı bölümünü aktarır; öğrenci ve sistem yöneticisi 403 alır.
  - **Kayıt:** Her dışa aktarma `StudentListExported` olarak işlem kaydına yazılır (satır sayısı ve filtreler).
  - **Kapsam:** Mobilde filtrelerin hepsi var, Excel yalnızca web'de.
- **Neden:** Gerçek `.xlsx` dosyasında Türkçe karakter ve sayı biçimi sorunu yok. Dosya cihazdan çıktığı için içerik en aza indirildi ve izlenebilir.

### K-137 · Ders listesi, ders notları, devamsızlık ve müfredat kapsam dışı
- **Durum:** 5.9, hoca gereksinimi (kullanıcı kararları). K-40, K-41 ve K-111'deki geçici ders uçlarının yerine geçer.
- **Karar:** Ders listesi, harf notları, transkript, devamsızlık ve müfredat (eksik zorunlu dersler) web, mobil ve API'den kaldırıldı.
  - `Courses`, `StudentCourseEnrollments`, `Curricula` ve `CurriculumCourses` tabloları `RemoveCourseData` migration'ıyla silindi.
  - Silmeden önce korunacak veri yeni yerine kopyalandı: mezuniyet AKTS'si ve bu dönem AKTS'si.
  - "Ders seçimi" görüşme konusu ve "Ders muafiyet talebi" belge türü kalır; danışmanlık konusudur, not verisi değildir.
  - Ekleme ve kayıt olma ekranları zaten yoktu (kontrol edildi).
- **Neden:** "Not bilgisi çekemiyoruz." Kullanılmayan tabloyu bırakmak şemayla kodu ayırırdı.

### K-138 · Tek uyarı türü: düşük GANO
- **Durum:** 5.9. K-33'ün yaşam döngüsü aynen geçerli.
- **Karar:** Devamsızlık, ders tekrarı ve eksik ders uyarıları kaldırıldı; yalnızca `LowGpa` kaldı.
  - Uyarı anahtarı (öğrenci, tür, dönem) oldu; `Alerts.CourseId` silindi.
  - Kaldırılan türlerdeki uyarı kayıtları migration'da silindi. Bağlı görüşme notları kaldı.
  - Okunmamış eski bildirim özetinde kaldırılmış bir tür varsa özet okunamaz sayılır ve o günün özeti sıfırdan başlar. Hata verilmez.
- **Neden:** Diğer uyarılar ders kaydına dayanıyordu. Panel, "Dikkat" durumu ve Senaryo 6 GANO ile çalışmaya devam eder.

### K-139 · OBİS'ten yalnızca toplamlar: GANO, AKTS, bu dönem AKTS'si, dönem ortalamaları
- **Durum:** 5.9 (kullanıcı kararı).
- **Karar:**
  - OBİS akademik durumuna "bu dönem kayıtlı AKTS" (`CurrentTermEcts`) eklendi ve `Students` tablosunda tutulur.
  - Toplam AKTS ve dönem ortalamaları (`StudentTermResults`) kalır.
  - Sahte servisin dönem ve dönem sonucu uçları kalıcı oldu: `GET /api/terms`, `GET /api/departments/{code}/term-results`.
  - Ders uçları silindi.
- **Neden:** Kullanıcı: "Kredi/AKTS'yi çekiyor gibi düşüneceğiz; yalnızca dersleri ve hangi dersten hangi notu aldığını bilmiyoruz."

### K-140 · Bölüm ayarları ayrı tabloda: GANO eşiği ve mezuniyet AKTS'si
- **Durum:** 5.9 (kullanıcı kararı). K-33'teki eşik tablosunun yerine geçer.
- **Karar:**
  - `DepartmentAlertSettings` yerine `DepartmentSettings` kullanılır: GANO eşiği ve mezuniyet AKTS'si. Varsayılan 2.00 / 240, sınırlar 0.01–4.00 ve 1–400.
  - Uç `GET/PUT /api/settings/department`; yalnızca bölüm başkanı, yalnızca kendi bölümü.
  - Web'de "Bölüm ayarları" sayfası. `Academic:GraduationEcts` ayarı kaldırıldı.
- **Neden:** "/ 240" paydası müfredattan geliyordu. `Departments` OBİS'e ait ve uygulama ona yazmaz (ilke 1), bu yüzden ayar uygulamanın kendi tablosunda durur.

### K-141 · Sahte veri notları içeride simüle eder, dışarı yalnızca toplam verir
- **Durum:** 5.9.
- **Karar:** `FakeObisDataSource`, GANO, dönem ortalaması ve AKTS'yi gerçekçi üretmek için iç ders planını (`FakeCoursePlan`, internal) kullanmaya devam eder. Ders ve not listesi dışarı verilmez.
  - Eski devamsızlık çekilişi yalnızca rastgele sayı sırası korunsun diye durur.
- **Neden:** Böylece demo öğrencilerin GANO'ları ve testlerdeki beklenen değerler değişmedi.

### K-142 · Bilgi formu fakültenin basılı formuyla (TF-ÖİŞL-13) aynı; burs alanları ayrı bölümde
- **Durum:** 6.1 (kullanıcı kararı; migration `AlignInfoFormWithFacultyForm`, onaylı).
- **Karar:**
  - **Yapı:** Form iki bölümdür. Birincisi fakülte formunun satırlarıdır, aynı sıra ve ifadelerle. İkincisi "Burs değerlendirme bilgileri"dir: hane kişi sayısı, gayrimenkul ve araç sayısı, çalışma türü ve geliri, milli sporcu, afetzede, raporsuz sağlık sorunu ve burs satırları.
  - **Eklenen alanlar:** uyruk, "Diğer" barınma açıklaması, aile telefonu, anne/baba sosyal güvence ve iş yeri, ailede engelli birey (anne/baba/kardeş + kardeş açıklaması), ailenin sahip oldukları (yazlık, dükkân, kira getiren ev, araba), üniversitedeki kardeş için kent içi/kent dışı ayrımı.
  - **Kaldırılan alanlar (verisiyle):** cinsiyet, medeni hâl, açık adres, yabancı dil, hobiler, anne/baba çalışma durumu, diğer notlar.
  - **Kalanlar:** "Ailenin ili" ve raporsuz sağlık sorunu, 5.8 filtreleri kullandığı için kalır.
  - **Migration:** EF'in otomatik tahmini yanlış sütunları bağladığı için elle yazıldı.
    - Üniversitedeki kardeş sayısı "kent dışı"na taşındı.
    - "Ailede engelli/bakıma muhtaç birey" "kardeş" olarak işaretlendi, açıklaması korundu.
    - "Diğer" barınmanın adresi açıklamaya taşındı.
  - **Burs puanı:** Kent içi + kent dışı toplamını kullanır (`SiblingsInUniversity` hesaplanan özelliktir, sütunu yoktur). Puan sonuçları değişmedi.
  - **Fakülte formundaki "EV":** Puanlama "ailesinin yanında" ile "öğrenci evi"ni ayırdığı için iki seçenek kalır; PDF'te ikisi de "EV" işaretlenir.
  - **Son üç satır** (burs, öğrenim kredisi, çalışma ve miktarları) saklanmaz; burs satırlarından ve çalışma bilgisinden türetilir.
- **Neden:** Hoca, formu fakültenin kendi formatında çıktı olarak almak istiyor. Kaldırılan alanlar ne fakülte formunda ne puanlamada kullanılıyordu (en az veri).

### K-143 · TC kimlik no saklanır (CLAUDE.md ilke 4 değişti, KVKK 3.0)
- **Durum:** 6.1 (kullanıcı kararı; önerilen seçenek PDF'te boş kutuydu, kullanıcı saklamayı seçti).
- **Karar:**
  - **Alan ve doğrulama:** `StudentInfoForms.NationalId` (nchar(11), isteğe bağlı). Sunucu 11 haneyi, ilk hanenin 0 olmamasını ve iki kontrol hanesini doğrular; web ve mobil aynı kuralı ön kontrol olarak tekrarlar.
  - **Görünürlük:** Formun geri kalanıyla aynı: öğrenci, aktif danışman, bölüm başkanı. Sistem yöneticisi göremez.
  - **Sınırlar:** Excel'e girmez (testle doğrulandı). İşlem kaydına değeri yazılmaz (sınıf `[AuditMasked]`).
  - **KVKK:** Aydınlatma metni 3.0 oldu: TC kimlik no, fakülte formunun yeni satırları ve PDF çıktısı eklendi. Herkes bir sonraki girişte yeniden onaylar.
  - **Sahte veri:** Demo ve test verisindeki numaralar algoritmaya uygun ama uydurmadır.
- **Neden:** Fakülte formunda TC satırı var ve kullanıcı PDF'in tam dolu çıkmasını istedi.

### K-144 · PDF sunucuda QuestPDF ile, fakülte formu düzeninde ve tek sayfa
- **Durum:** 6.1 (yeni paket QuestPDF 2026.9.2, Community lisansı, onaylı).
- **Karar:**
  - **Katman:** PDF Infrastructure'da `InfoFormPdfWriter` ile üretilir; Application yalnızca `IInfoFormPdfWriter` ve `InfoFormPdfData`'yı bilir (Excel'deki desen).
  - **Uçlar:** `GET /api/student/info-form/pdf` (öğrenci) ve `GET /api/students/{id}/info-form/pdf` (aktif danışman, bölüm başkanı).
    - Erişim formu görüntülemeyle aynı kurala bağlıdır.
    - Danışman/başkan indirmesi `InfoFormPdfExported` olarak kayda geçer.
    - Yanıt `private, no-store` başlığıyla döner. Form doldurulmamışsa 404.
  - **Düzen:** A4, 1 cm kenar boşluğu. Sütun oranları docx tablolarından alındı.
    - **Başlık:** Logo (gömülü kaynak), "TF-ÖİŞL-13", revizyon tarihi ve gerçek sayfa numarası.
    - **İşaret kutuları:** Kutu ve yazısı bölünmez bir parçadır, satır sonunda bütün olarak alta geçer.
    - **Tek sayfa:** İçerik sığmazsa orantılı küçültülür (`ScaleToFit`); en uzun izinli metinlerle test edildi.
    - **Yazı tipi:** Lato (QuestPDF ile gelir). Calibri lisanslıdır, dağıtılamaz.
    - **Tarih:** Basılı resmî form gibi `dd.MM.yyyy`.
    - **Boş kalanlar:** Doldurulmamış alanlar ve imza kutusu boş bırakılır, elle doldurulabilir.
- **Neden:** Web ve mobilden aynı çıktı alınır, indirme kayda geçer. Tarayıcıdan yazdırma mobilde olmazdı ve görünüm tarayıcıya göre değişirdi.

### K-145 · Mobilde PDF "Birlikte aç / Paylaş" ile açılır
> **Geçersiz (10.2):** Mobil uygulama kaldırıldı (K-205).

- **Durum:** 6.1.
- **Karar:** Mobilde PDF önbelleğe indirilir ve `expo-sharing` ile açılır (belgelerdeki yöntem). Dosya adına zaman damgası eklenir; böylece form güncellenince eski önbellek dosyası açılmaz. Yeni paket eklenmedi.
- **Neden:** Belgelerle aynı deneyim; erişim token'ı bellekte olduğu için düz bağlantı kullanılamaz.

### K-146 · Danışman atamaları yalnızca OBİS'ten; bölüm başkanı salt okunur görür
- **Durum:** 6.2 (hocanın kararı, kullanıcı onaylı). Rapordaki F11 ve Senaryo 5'ten (yöneticinin atama yapması) bilinçli sapma. K-22, K-23, K-25 ve K-26 geçersiz oldu.
- **Karar:**
  - **Uç ve servis:** `POST /api/advisor-assignments` ve atama servisi kaldırıldı. Hiçbir rol uygulamadan danışman atayamaz ya da değiştiremez; uç 404 döner.
  - **Bölüm başkanının ekranı:** "Danışman atamaları" ekranı salt okunur oldu. Kalanlar: öğrenci listesi, filtreler (danışmanı yok / danışmanı pasif), danışmanların öğrenci sayıları, atama geçmişi.
  - **Senkronizasyon:** Her zaman OBİS kazanır. 6.2 öncesinde elle yapılmış atamalar, OBİS'teki danışmandan farklıysa ilk senkronizasyonda kapatılır ve OBİS'teki danışman atanır. Geçmiş silinmez; eski kayıtlar geçmişte "Elle (eski)" olarak görünür. Geliştirme veritabanında 2 elle atama bu şekilde OBİS'e döndü.
  - **Kalkan filtre:** "OBİS'ten farklı" filtresi ve uyarısı kaldırıldı, çünkü artık bu durum oluşamaz. `Students.ObisAdvisorId` sütunu kaldı; OBİS'ten gelen bilgi olarak duruyor.
  - **Veritabanı:** Migration yok. `AssignmentSource.Manual` değeri eski kayıtlar için enum'da kaldı; `AdvisorAssignment.Note` alanı da eski kayıtların notları için duruyor.
  - **Danışman değişikliğinin sonuçları değişmedi:** Eski danışmanın açık randevuları iptal edilir, "danışmanınız değişti" ve "yeni öğrenci atandı" bildirimleri gider, eski notlar yeni danışmana salt okunur görünür. Hepsi senkronizasyonda olur.
  - **Testler:** Bu sonuçları sınayan testler değişikliği `TestObis.ReassignAsync` ile kurar; bu yardımcı senkronizasyonun adımlarını aynı sırayla uygular.
  - **Kabul testi:** Senaryo 5 "bölüm başkanı görür, kimse atama yapamaz" olarak yeniden yazıldı (53 kontrol).
- **Neden:** Hoca: danışman ataması bölüm başkanının bu sistemden yapacağı bir iş değil; resmî atama OBİS'te. Sistemle OBİS'in farklı danışman göstermesi de böylece imkânsız hâle gelir (ilke 1: OBİS resmî verinin sahibi).

### K-147 · Giriş ekranında demo hızlı giriş düğmeleri
- **Durum:** Sunum kolaylığı (kullanıcı isteği, 2 Ara 2026).
- **Karar:** Giriş ekranında öğrenci (Mehmet Yılmaz), danışman (Ayşe Kaya) ve bölüm başkanı (Furkan Sarı) için tek tıkla giriş düğmeleri var. Düğme normal giriş isteğini demo hesap ve ortak demo şifresiyle gönderir; sunucuda hiçbir şey değişmedi (şifreyi yine sahte OBİS doğrular). Yalnızca geliştirme sürümünde görünür (web `import.meta.env.DEV`, mobil `__DEV__`); üretim derlemesinde kod tamamen atılır. İstenirse `VITE_DEMO_LOGIN=true` / `EXPO_PUBLIC_DEMO_LOGIN=true` ile açılır.
- **Neden:** Sunumda hesaplar arasında geçerken e-posta ve şifreyi kopyalayıp yapıştırmamak için. Demo hesaplar zaten README'de açık; gerçek kurulumda düğmeler olmadığı için güvenlik etkisi yok.

### K-148 · Sahte OBİS servisi okulun test servisinin sözleşmesini konuşur
- **Durum:** 7.1 (kullanıcı isteği, 4 Ara 2026; `okul-test-api` dalı). K-116'daki "OBİS kimlik doğrulama ucunun sözleşmesi" ve 5.1'deki ObisMock uçları bunun yerine geçti.
- **Karar:**
  - **Sözleşme:** ObisMock, okulun verdiği test servisinin (https://tf.selcuk.edu.tr/testapi) uçlarını, Türkçe `snake_case` alan adlarını, sıralamasını ve 404/422 yanıtlarını birebir sunar. Uçlar `/testapi` altındadır.
  - **Okul servisine geçiş:** Uygulama (`HttpObisDataSource`, `HttpObisAuthenticator`) yalnızca bu sözleşmeyi bilir. Okul servisine geçmek için `Obis:Http:BaseUrl` = `https://tf.selcuk.edu.tr/testapi` yeterlidir.
  - **İstek trafiği:** Senkronizasyon istekleri sırayla gider: birim personeli + personel başına bir istek. İstekler arasına `Obis:Http:RequestDelayMilliseconds` (varsayılan 250 ms) kadar bekleme konur. 429 yanıtı ayrı bir mesajla bildirilir.
  - **Servisin vermediği bilgiler:**
    - **E-posta:** kuraldan türetilir. Personel için adın ilk harfi + soyad, Türkçe harfler ASCII'ye çevrilir (okulun örneği: Ecrin Karaca → `ekaraca@selcuk.edu.tr`). Öğrenci için `no@ogr.selcuk.edu.tr`.
    - **Ad / soyad:** "Ad Soyad" alanı son kelimeden bölünür.
    - **Öğrenim durumu:** Aktif ve Mezuniyet Aşamasında → `Active`; Kayıt Dondurmuş → `Frozen`; Pasif → `Withdrawn`.
    - **GANO:** `0.00` → "henüz yok" (servis dönemi tamamlanmamış 1. sınıflara 0.00 veriyor).
    - **Kayıt tarihi:** sınıftan tahmin edilir. Danışmanlığın başlangıcı, atamanın ilk görüldüğü gündür.
    - **Boş kalanlar:** bölüm başkanı, dönemler, dönem sonuçları, AKTS, öğretim türü, disiplin cezası, normal süreyi aşma.
  - **Sahte veri:** `FakeObisDataSource`'tan üretilir, okul servisinin görünümüne çevrilir.
    - Siciller rakamdır (`P1001` → `1001`).
    - Danışmanlığı olmayan 2 araştırma görevlisi personel listesindedir.
    - Personel ve öğrenci şifreleri ayrıdır (`ObisMock:PersonnelPassword` / `StudentPassword`).
    - Pasif öğrencinin hesabı doğrulanmaz.
  - **Değişmeyen:** `Obis:Source = Fake` (testler) olduğu gibi kaldı.
- **Neden:** Okulun verdiği servis şimdilik tek gerçek sözleşme. Sahte servis onu taklit ederse uygulamanın okul servisinde nasıl davranacağı geliştirmede görülür, geçiş yalnızca adres değişikliği olur. Servisin vermediği bilgiler için yapılan varsayımlar ve bunların web sitesinde yol açtığı kırılmalar `planlar/7.1-okul-test-api.md`'de listelendi.

### K-149 · Geliştirmede OBİS kaynağı giriş ekranından seçilir

- **Karar:** Geliştirmede giriş ekranındaki küçük bir seçiciyle OBİS kaynağı değiştirilebilir: sahte OBİS servisi (ObisMock) ya da okulun test servisi (`Obis:SourceSwitch`, plan 7.2).
  - **Her kaynağın kendi veritabanı:** `OgrenciDanismanlik_Mock`, `OgrenciDanismanlik_OkulTestApi`. Seçim değişince uygulama o veritabanına geçer, migration'lar uygulanır, veritabanı boşsa senkronizasyon bir kez çalışır.
  - **Oturumlar:** token, üretildiği kaynağı (`obis_src`) taşır; kaynak değişince eski oturumlar reddedilir.
  - **Uç:** `GET/PUT /api/dev/obis-source`, anonim; yalnızca Development ortamında ve `Obis:SourceSwitch:Enabled` açıkken vardır, aksi halde 404.
  - **Hızlı giriş:** düğmeler seçili kaynağın kurgusal hesaplarıyla dolar (`web/src/lib/demoAccounts.ts`).
  - **Değişmeyen:** seçim kapalıyken (testler, yayın) bağlantı dizesi ve adres eskisi gibidir.
- **Neden:** İki kaynak aynı veritabanını paylaşsaydı senkronizasyon birinin öğrencilerini diğeriyle pasife alırdı ve aynı kullanıcı Id'si iki kaynakta farklı kişiye denk gelebilirdi. Kaynak başına veritabanı ve kaynağa bağlı token bunu önler. Seçim bellekte tutulur; API yeniden başlayınca varsayılana (Mock) döner.

### K-150 · Müsaitlik dışında kalan randevular silinmez, danışmana bildirilir

- **Karar:** Danışman müsaitliğini değiştirince yeni aralıkların dışında kalan randevular (başlamamış bekleyen / önerilmiş / onaylı) silinmez ve otomatik iptal edilmez.
  - Kaydetmeden önce danışmana liste gösterilir (`POST /api/availability/me/impact`).
  - Kayıttan sonra randevular Randevular sayfasında ayrı bölümde durur (`view=OutsideAvailability`). Danışman yeni saat önerir ya da iptal eder.
  - Onaylı randevuya yeni saat önerisi yalnızca bu durumda açılır; randevu öneriye döner ve öğrenciye açıklama yazmak zorunludur.
  - Haftalık müsaitlik mantığı ve şema değişmedi (plan 7.3).
- **Neden:** Kullanıcı, müsaitlik mantığına dokunulmadan yalnızca etkilenen randevuların danışmana bildirilmesini istedi. Otomatik iptal, danışmanın fark etmeden öğrencinin randevusunu düşürmesine yol açardı. Silmemek de mevcut davranışla uyumlu.

---

## Aşama 8.1: Randevuda "Diğer" başlığı ve takip nedeni

### K-151 · "Diğer" konusunun başlığı ayrı sütunda, zorunluluk uygulamada

- **Karar:** Öğrenci randevu talebinde "Diğer"i seçerse kısa bir konu başlığı (en fazla 100 karakter) yazmak zorundadır. Başlık açıklamadan ayrı bir sütunda (`Appointments.TopicTitle`) tutulur.
  - Veritabanı kuralı yalnızca "başlık varsa konu Diğer olmalı" der; zorunluluk uygulamada denetlenir, çünkü 8.1'den önceki "Diğer" randevularında başlık yoktur.
  - Konu her yerde "Diğer: <başlık>" biçiminde gösterilir.
- **Neden:** Hoca, açıklamadan ayrı, kısa ve zorunlu bir başlık istedi. Mevcut "Açıklama" alanı ise uzun ve isteğe bağlı. Ayrı sütun, başlığın listelerde ve panelde kısa bir etiket olarak gösterilmesini de kolaylaştırır.

### K-152 · Takip nedeni notta tutulur, öğrenciye gösterilmez

- **Karar:** Görüşme notunda "takip gerekiyor" işaretlenirken neden yazmak zorunludur (`MeetingNotes.FollowUpReason`, en fazla 300 karakter). İşaret kalkınca neden silinir.
  - Neden; öğrenci detayının "Takipte" satırında, zaman çizelgesinde ve panelin dikkat listesi ile planlanan görüşmeler listesinde görünür.
  - Danışman ve bölüm başkanı görür, öğrenci görmez (öğrencinin not tipinde alan yok, K-20 / K-75).
  - Değeri audit log'a yazılmaz. Eski takip notlarında "Belirtilmemiş" yazar.
- **Neden:** Takip, öğrencinin en son notundaki işaretten geliyor (K-31). Bu yüzden nedenin aynı notta tutulması ayrı bir tablo gerektirmez ve işaretle birlikte yaşar. Takip nedeni danışmanın iç değerlendirmesidir; diğer takip bilgileri gibi öğrenciye gitmez.

## Aşama 8.2: Adım adım bilgi formu, taslak ve doluluk yüzdesi

### K-153 · Taslak ve gönderilmiş form aynı tabloda; gönderilmiş form taslağa düşmez

- **Karar:** Taslak ayrı bir tabloda tutulmaz. `StudentInfoForms.SubmittedAt` boşsa form taslaktır.
  - Zorunlu alanların sütunları boş olabilir. Böylece "cevaplanmadı" ile "hayır" birbirinden ayrılır.
  - Taslak `PUT` ile boş alanlarla kaydedilir (yalnızca biçim denetlenir). Gönderme ayrı bir uçtadır (`POST …/submit`) ve %100 doluluk ile beyan ister.
  - Gönderilmiş formun `PUT` ile kaydı da tüm zorunlu alanları ister; form taslağa dönmez.
- **Neden:** Tek tablo, danışmanın taslağı da aynı görünümle görmesini sağlar ve formu iki yere kopyalamaz (normalize şema). Gönderilmiş formun taslağa düşmesi, gönderilmiş formdan hesaplanan burs puanının ve PDF'in sessizce kaybolması demek olurdu.

### K-154 · Zorunlu alanlar ve doluluk tek noktada, yüzde saklanmaz

- **Karar:** Zorunlu alan listesi, adımları ve koşulları Application'daki `InfoFormCompletion`'dadır.
  - Gönderim hataları ("… zorunludur."), öğrencinin adım durumları ve listedeki yüzde buradan üretilir.
  - Web ve mobil yüzdeyi hesaplamaz.
  - Koşullu alanlar yalnızca koşul sağlanınca sayılır. Beyan sayılmaz.
  - Yüzde aşağı yuvarlanır (%100 = hepsi dolu). Saklanmaz, her istekte hesaplanır.
  - Liste kullanıcıyla belirlendi: burs puanlamasının kullandığı alanlar, iletişim ve filtrelerin kullandığı alanlar. Anne ve baba adı zorunlu değil.
- **Neden:** Listenin üç yerde (sunucu, web, mobil) tekrarlanması, birinin unutulup yüzdelerin farklı çıkmasına yol açardı. Yüzde formdan türetilen bir değerdir; saklanırsa liste değiştiğinde eskir.

### K-155 · Burs puanı, PDF ve form filtreleri yalnızca gönderilmiş formdan

- **Karar:** Burs puanı, fakülte formu PDF'i, forma dayanan liste filtreleri ve Excel'deki form alanları yalnızca gönderilmiş formu kullanır.
  - Taslakta puan yerine "Form gönderilmedi" yazar; PDF istenirse 404 döner.
  - Danışman ve bölüm başkanı taslağın değerlerini "Taslak — öğrenci henüz göndermedi" uyarısıyla salt okunur görür.
- **Neden:** Taslak, öğrencinin henüz doğruluğunu beyan etmediği bilgidir. Puan ve resmi form çıktısı beyan edilmiş bilgiye dayanmalıdır. Taslağı göstermek ise danışmanın eksik formu takip etmesine yarar (kullanıcı kararı).

### K-156 · "Form doldurmuş" filtresi "Form durumu" oldu

- **Karar:** Öğrenci listesindeki "Form" sütunu ve "Form durumu" filtresi (`formStatus`: Gönderildi / Taslak / Açılmadı) eski "Form doldurmuş" filtresinin (`formFilled`, 5.8) yerini aldı.
  - Rozet durumu metinle söyler: "Gönderildi", "Taslak · %70", "Açılmadı". Renkler sırasıyla yeşil, turuncu ve gri.
  - Excel'e "Form durumu" ve "Form doluluğu (%)" sütunları eklendi.
- **Neden:** Taslağın gelmesiyle "doldurmuş" belirsizleşti (taslak doldurulmuş mu sayılır?). Üç durum hocanın görmek istediği bilgiyi, yani kimin ne kadar doldurduğunu doğrudan verir.

## Aşama 8.3: Dinamik (özel) filtre

### K-157 · Özel filtre izinli alan listesiyle; sütun adı istekten gelmez

- **Karar:** Hocanın "veritabanındaki bütün alanlara göre" filtre isteği, anlamlı her alanı içeren sunucu tarafı bir katalogla karşılanır (`StudentFilterCatalog`, 57 alan, 6 grup). Her alanın sorgulanma biçimi (öğrenci sütunu, gönderilmiş form, sayım, hesap) sunucuda tanımlıdır. Değer, alanın kendi türünde (sayı, tarih, evet/hayır, enum, il) sorguya girer.
  - T.C. no, telefon, e-posta, adres, ad-soyad ve serbest açıklama metinleri katalogda yoktur.
  - Sağlık alanları yalnızca evet/hayır ve oran olarak vardır (kullanıcı kararı).
  - Web ve mobil alan listesini, işlem adlarını, seçenekleri ve sınırları sunucudan alır (`GET /api/students/filter-fields`).
- **Neden:** Sütun adını istekten alıp sorgu kurmak, yetkisiz veriye ve sorgu hilelerine kapı açar. Ayrıca kişisel verinin (KVKK) hangi alanlarla aranabileceğini denetlenemez hale getirir. Katalog yeni alanı tek satırla eklemeye izin verir; listenin web ve mobilde tekrarlanmasını da önler (K-154 ile aynı gerekçe).

### K-158 · Koşul biçimi "alan:işlem:değer", VE ile, en fazla 10

- **Karar:** Koşullar API'de `c=alan:işlem:değer` olarak tekrarlanır (ör. `gpa:gt:3.30`, `birthProvince:in:42,6`, `age:between:20..25`, `housing:empty`).
  - Hepsi sağlanmalıdır (VE); hazır filtrelerle birlikte çalışır.
  - En fazla 10 koşul verilebilir. Tek bir hatalı koşul tüm isteği Türkçe mesajla reddeder (400).
  - Web adres çubuğunda aynı metni `k` anahtarıyla tutar. Bağlantı paylaşılabilir ve yer imine eklenebilir; kayıtlı filtre tablosu yok (kullanıcı kararı).
- **Neden:** Metin biçimi adres çubuğunda okunur, işlem kaydına olduğu gibi yazılır ve Excel isteğine aynen gider. VE, hazır filtrelerin mantığıyla aynıdır; VEYA desteği listenin neden o öğrencileri gösterdiğini anlamayı zorlaştırırdı (kullanıcı kararı). 10 sınırı, sorgunun büyümesini engeller ve pratikte yeterlidir.

### K-159 · Form koşulları yalnızca gönderilmiş formda; "cevaplanmamış" taslağı da görür

- **Karar:** Bilgi formu alanlarındaki koşullar yalnızca gönderilmiş formda aranır (K-155). Formu olmayan ya da taslaktaki öğrenci, "≠" ve "şunlardan biri değil" dahil hiçbir form koşuluna girmez. İstisnalar:
  - "cevaplanmamış" işlemi taslağı da görür: taslakta doldurulmuş alan cevaplanmış sayılır, formu olmayan öğrenci cevaplanmamıştır;
  - form durumu ve doluluk alanları taslağı da görür;
  - KYK "hayır" yalnızca formunu göndermiş öğrencide geçerlidir.
- **Neden:** Beyan edilmemiş bilgiyle süzmek, danışmanı yanlış sonuca götürür; "≠ Konya" listesine formu hiç olmayan öğrencinin girmesi buna örnektir. "Cevaplanmamış" ise eksik bilgiyi bulmak içindir; taslakta yazılmış bir alan eksik değildir.

### K-160 · Hesaplanan alanlar: yaş, kişi başı gelir SQL'de; puan ve doluluk bellekte

- **Karar:** Yaş saklanmaz.
  - SQL'de doğum tarihi karşılaştırmasına çevrilir. Bugünün tarihi İstanbul'a göre alınır (`IAppClock`). Yaş ≥ n ⇔ doğum ≤ bugün − n yıl.
  - Kişi başı gelir (gelir ÷ hane) ve okuyan kardeş sayısı da SQL'de hesaplanır.
  - Burs puanı, yemek bursu ihtiyacı ve form doluluğu saklanmadığı için, diğer koşullardan sonra kalan adaylarda tek hesap noktasında bellekte hesaplanıp süzülür (5.8'deki puan filtresiyle aynı yol).
- **Neden:** Saklanan yaş her gün eskirdi. Doğum tarihine çevirmek, sorgunun veritabanında kalmasını ve sayfalamanın doğru çalışmasını sağlar. Puan ve doluluk tek noktada hesaplanır (K-134, K-154); kopyası saklanırsa ayar ya da form değişince tutarsız olurdu.

## Aşama 8.4: Görüşmeleri Excel'e aktarma

### K-161 · Görüşmeler Excel'ine not metinleri her zaman girer

- **Karar:** Özet, karar, sonraki adım ve takip nedeni dosyaya her zaman yazılır (kullanıcı kararı). Paylaşılmamış notlar da girer; "Öğrenciyle paylaşıldı" sütunu ayırır. Önlemler:
  - penceredeki uyarı ("metinleri de bulunur; kişisel bilgi içerebilir, paylaşırken dikkat edin") ve dosyadaki "Bilgi" sayfasındaki KVKK notu;
  - işlem kaydı (`MeetingNotesExported`: kim, kaç görüşme ve öğrenci, aralık, filtreler; metinler kayda girmez);
  - metinler düz metin yazılır ("=" ile başlayan not formül olarak çalışmaz).
- **Neden:** Hocanın görmek istediği içerik görüşmenin kendisidir; metinsiz dosya yalnızca tarih listesi olurdu. Dosyayı alabilenler (aktif danışman, bölüm başkanı) bu metinleri ekranda zaten görüyor; yeni bir erişim açılmıyor. 5.8'deki öğrenci Excel'inde açıklama metinlerinin olmaması ayrı bir karardır: orada metinler başka amaçla (burs, sağlık) toplanmıştır.

### K-162 · Öğrenci seçimi öğrenci listesinin filtresinden; yetki zaman çizelgesiyle aynı

- **Karar:** Listeden alınan dosyadaki öğrenciler, listenin filtresiyle (hazır filtreler ve 8.3 koşulları) aynı sorgudan gelir (`IStudentQueryService.SelectStudentIdsAsync`). Ayrı bir "Görüşmeler" sayfası yapılmadı. Tek öğrenci için öğrenci detayındaki görüşme notları kartında düğme var.
  - Danışman aktif öğrencilerinin notlarını alır; önceki danışmanların yazdıkları dahil.
  - Bölüm başkanı bölümünün tüm notlarını alır.
  - Öğrenci ve sistem yöneticisi alamaz.
- **Neden:** "GANO'su 2'nin altındaki öğrencilerle bu dönem yapılan görüşmeler" gibi sorular, mevcut filtrelerle sorulmuş olur. Filtre tek yerde kalır (K-158'deki gibi). Yetki ekranla aynıdır; dosya ekranda görülmeyen hiçbir şeyi açmaz.

### K-163 · İki sayfa, varsayılan aralık "bu dönem", 10.000 satır sınırı

- **Karar:**
  - "Görüşmeler" sayfasında her satır bir nottur (öğrenciler listedeki sırayla, notlar eskiden yeniye).
  - "Öğrenci özeti" sayfasında her filtreli öğrenci yer alır, aralıkta görüşülmemişler 0 ile.
  - Tarih aralığı varsayılan olarak bu dönemdir; dönem tanımlı değilse son 12 ay. "Tümü" ve serbest aralık da seçilebilir.
  - Tek dosyada en fazla 10.000 görüşme; fazlası Türkçe mesajla reddedilir.
- **Neden:** Özet sayfası "kiminle hiç görüşülmemiş" sorusunu doğrudan cevaplar. Danışmanlık dönemlik yürüdüğü için dönem doğal varsayılandır. Sınır yalnızca sunucuyu korur; bölüm başına birkaç bin not beklenir.

### K-164 · Müsaitlik dönem başına; dönem akademik yıl + güz / bahar, Terms'e bağlanmaz

- **Karar:** Her dönemin (güz / bahar) ayrı haftalık programı vardır (kullanıcı kararı; "güz / bahar şablonu" önerisi seçilmedi). `AdvisorAvailabilities` satırı `AcademicYear` + `Season` taşır; `Terms` tablosuna yabancı anahtar yoktur. Yaz okulunun ayrı programı yoktur.
  - Migration `AddAvailabilityTerm`: mevcut satırlar güncel döneme atanır (veri kaybı yok).
  - Yeni dönemde danışman "Başka dönemden kopyala" ile başlar; kopya forma doldurulur, kaydedilince seçili döneme yazılır (yeni uç yok).
- **Neden:** Gelecek dönem OBİS'ten ancak başladığında gelir (`Terms` yalnızca başlamış dönemleri tutar), ama danışman bahar programını güzde girebilmelidir. Dönem başına program geçmiş dönemleri de olduğu gibi saklar (arşiv); şablon yaklaşımında geçen yılın programı üzerine yazılırdı.

### K-165 · Tarih → dönem: OBİS dönemi, yoksa ay kuralı; her gün kendi döneminin saatlerini alır

- **Karar:** Bir tarih OBİS'teki bir güz / bahar döneminin aralığındaysa o döneme, değilse ay kuralına göre (Eylül–Ocak güz, Şubat–Ağustos bahar) düşer (`AvailabilityTermRules.ForDate`).
  - Dilimler gün gün o günün döneminin programından üretilir; 28 günlük ufuk iki döneme yayılırsa ikisi birlikte görünür. Talep, öneri ve "müsaitlik dışı" denetimi de günün dönemine göredir.
  - "Güncel dönem" aynı kuralla bugünün dönemidir (üst bardaki `TermCalendar`'ın "son başlamış dönem"inden farklı olarak dönem arasında da doğru dönemi verir).
  - Program değişikliğinin etkisi (K-150) yalnızca o döneme düşen randevuları listeler.
- **Neden:** OBİS dönemi biliniyorsa en doğrusu odur; bilinmeyen gelecek dönem ve dönem araları için basit ve öngörülebilir bir kural gerekir. Dönem arasında (ör. ocak sonu) randevu almak mümkün kalır.

### K-166 · Danışman yalnızca bu ve sonraki dönemi düzenler

- **Karar:** Geçmiş dönemler salt okunur, sonraki dönemden sonrası düzenlenemez (400, Türkçe mesaj). Dönem verilmeyen istek güncel döneme yazar (8.5 öncesi istemciler ve kabul betiği bozulmaz). Dönem seçici: sonraki, güncel ve programı olan geçmiş dönemler.
- **Neden:** Geçmiş dönemin programı o dönemde verilen randevuların dayanağıdır; değişmesi kayıtları anlamsızlaştırır. İki dönemden fazlası için program girmenin pratik bir karşılığı yok.

### K-167 · Bölüm başkanına "Görüşme saatleri" ekranı, Excel ve PDF

- **Karar:** Bölüm başkanı (yalnızca bölüm yetkilisi görünümü) yeni "Görüşme saatleri" sayfasında dönemi seçer. Kendi bölümünün aktif danışmanlarının haftalık saatlerini, haftalık toplamı ve programı girilmemiş danışmanları (turuncu "Girilmedi") görür. Aynı veri Excel ("Görüşme saatleri", "Danışman özeti", "Bilgi") ya da A4 yatay PDF (ilan panosuna asılabilecek tablo) olarak iner.
  - Çıktıda yalnızca saatler var; randevu sayıları yok (kullanıcı kararı).
  - İndirme işlem kaydına yazılır (`DepartmentAvailabilityExported`: biçim, dönem, sayılar).
  - Danışman, öğrenci ve sistem yöneticisi bu uçlara erişemez (403).
- **Neden:** Hoca bölüm başkanının dönemin görüşme saatlerini görmesini ve çıktısını alabilmesini istedi. Ekran, çıktıdan önce eksik programı fark etmeyi sağlar. Öğrenci verisi içermez, yine de dışa aktarma diğer çıktılar gibi kayda geçer.

### K-168 · Belge kategorisini danışman açar; tarih aralığı ve seçilen öğrenciler

- **Karar:** Danışman istediği belge için kategori açar (`DocumentCategories`). Kategorinin açılış ve son günü olur (dahil, en fazla bir yıl) ve kategori seçilen öğrencilere açılır (`DocumentCategoryStudents`). Kategori danışmana aittir ve yalnızca sahibi yönetir.
  - Öğrenci olarak yalnızca danışmanın aktif öğrencileri eklenir.
  - Belgesi olan kategori silinmez, yalnızca kapatılır; kapatılmış kategori düzenlenmez.
  - Öğrenci yalnızca şu anki aktif danışmanının ona açtığı kategorileri görür. Danışman değişince eski kategoriler görünmez; yüklenmiş belgeler kategori adıyla kalır.
  - Öğrenciye açık olmayan kategoriye yükleme 404 döner (varlığı sızmaz).
  - Kapanmış kategoriye yeni belge yüklenmez, ama istenen düzeltme gönderilebilir.
- **Neden:** Hoca belgelerin kategorilere ayrılmasını ve belli tarihlerde açık olmasını istedi. Hangi belgenin kimden isteneceğini danışman bilir (kullanıcı kararı). Seçilen öğrenciler sayesinde "staj defteri yalnızca 4. sınıflardan" gibi istekler yapılabilir. Silme yerine kapatma, yüklenmiş belgelerin bağını korur.

### K-169 · Hazır türlerden yalnızca "Diğer" kalır; eski türler yalnızca görünür

- **Karar:** Yeni yükleme ya bir kategoriye (`DocumentType.Category` + `DocumentCategoryId`) ya da "Diğer"e (açıklama zorunlu) yapılır. Staj / Dilekçe / Ders muafiyeti türleri enum'da kalır, eski belgeler bu adlarla görünür, ama yeni yüklemede 400 döner. Kategori ile tür tutarlılığını kontrol kuralı korur (`CK_Documents_Category`). Listelerde ve bildirimlerde "Belge" sütunu kategori adını gösterir.
- **Neden:** Sabit türler bölümün gerçek ihtiyacına uymuyordu; kategoriler bunların yerini alır (kullanıcı kararı). Eski kayıtları taşımak gerekmez, eski türler kayıtlarda olduğu gibi kalır.

### K-170 · Kategori açılınca seçilen öğrencilere sistem içi bildirim

- **Karar:** Kategori açılınca seçilen öğrencilere `DocumentRequested` bildirimi gider. Metin: "Danışmanınız "X" belgesini istiyor · Son gün: …"; açılış ileri bir gündeyse açılış tarihi de yazar. Düzenlemede yalnızca yeni eklenen öğrencilere gider. Bildirim kategoriyle aynı `SaveChanges` içinde yazılır.
- **Neden:** Öğrencinin belge istendiğini fark etmesi gerekir (kullanıcı kararı). Var olan öğrencilere her düzenlemede yeniden bildirim gitmesi gürültü olurdu. E-posta 8.7'de ele alınacak.

### K-171 · Dönem sonu arşivi otomatik: işi bitmiş geçmiş dönem belgeleri

- **Karar:** Ayrı bir arşivleme işlemi yoktur. Belgenin dönemi yüklendiği günün dönemidir (K-165 kuralı). Bu dönemden önce yüklenmiş ve işi bitmiş belge (incelendi ya da düzeltmesi gönderildi) arşivdedir.
  - Bekleyen ve düzeltme beklenen belgeler iş bitene kadar "Bu dönem"de kalır.
  - Web'de "Bu dönem" / "Arşiv" sekmeleri var; arşivde dönem seçilir ve belgeler salt okunurdur.
  - Mobil yalnızca bu dönemi gösterir.
  - `GET /api/documents` için varsayılan kapsam `All`; öğrenci detayı ve eski istemciler değişmez.
  - Migration'ın geri alınması kategori belgelerini "Diğer"e çevirir ve kategori adını açıklamaya yazar.
- **Neden:** Dönem sonunda listenin kendiliğinden temizlenmesi istendi (kullanıcı kararı). Hesaplanan arşiv, zamanlanmış bir iş ve ek bir sütun gerektirmez. Bitmemiş işin arşive düşmesi ise danışmanın onu kaçırmasına yol açardı.

### K-172 · Mail önce kuyruğa yazılır, arka planda SMTP ile gönderilir

- **Durum:** 8.7, hoca isteği ("öğrenciye mail atılabilsin").
- **Karar:** Gönderim isteği maili göndermez, veritabanına yazar: bir `EmailBatch` ve öğrenci başına bir `EmailMessage` (doldurulmuş konu ve metinle).
  - `EmailBackgroundService` her 10 saniyede kuyruğu işler. Dakikada en fazla 60 mail gönderir; hata olursa 5 ve 30 dakika sonra yeniden dener, 3. denemeden sonra `Failed` olur.
  - SMTP `IEmailSender` arkasındadır. Uygulamada MailKit kullanılır; testlerde `FakeEmailSender`.
  - Geliştirmede Mailpit (docker-compose, arayüz http://localhost:8025) kullanılır. Zimbra bilgisi gelince yalnızca `Email:Smtp` ayarı değişir.
  - Gönderen sistem adresidir, Reply-To danışmanın kurumsal adresidir. Mail düz metin olarak gider.
  - `Email:Enabled=false` (varsayılan) iken gönderim 409 döner ve arka plan işi çalışmaz.
- **Neden:** 500 öğrenciye gönderim isteği uzun sürer ve SMTP hatasıyla yarıda kalabilirdi. Kuyruk, hız sınırı ve yeniden deneme kurumsal sunucuyu zorlamaz ve hangi maillerin gidemediğini gösterir. Yanıtın danışmana gitmesi, öğrencinin sistem adresine yazmasını önler.

### K-173 · Alıcılar: yalnızca aktif öğrenciler; okul, kişisel ya da ikisi

- **Karar:** Danışman yalnızca aktif atanmış öğrencilerine yazar (`IStudentAccessPolicy` + `IsActive`). Görünmeyen bir id varsa istek 403 döner. Tek gönderim en fazla 500 öğrencidir.
  - Alıcılar ya seçilen öğrencilerdir ya da öğrenci listesindeki hazır ve özel süzgeçlere uyanlardır (`SelectStudentIdsAsync`, Excel ile aynı).
  - Kişisel adres yalnızca **gönderilmiş** bilgi formundan alınır; yoksa okul adresi kullanılır ve önizleme bunu sayar. "İkisi" seçilince aynı adres tekrar edilmez.
  - Bölüm başkanı öğrenci detayında gönderilen mailleri salt okunur görür. Öğrenci ve sistem yöneticisi görmez.
- **Neden:** Adresi danışman seçer (kullanıcı kararı). Taslaktaki adres öğrencinin onaylamadığı bir veri olabilir. Toplu gönderimde ekrandaki süzgeçlerin aynen kullanılması, danışmanın gördüğü listeyle gönderdiği listenin aynı olmasını sağlar.

### K-174 · Hazır şablonlar ve danışmanın kendi şablonları; sabit alan listesi

- **Karar:** Kodda 4 hazır şablon vardır (görüşmeye çağrı, belge hatırlatması, bilgi formu, duyuru); anahtarları `builtin:*`. Danışman en fazla 50 kendi şablonunu tutar, hazır şablonu kopyalayıp düzenleyebilir.
  - Konu ve metinde yalnızca `{ad}`, `{soyad}`, `{ogrenciNo}`, `{danisman}`, `{bolum}` kullanılabilir. Bilinmeyen alan 400 döner.
  - Elle yazılan maillere sistemden gönderildiğini ve yanıtın danışmana gideceğini söyleyen altbilgi eklenir.
- **Neden:** Hazır ve kendi şablonları kullanıcı kararıdır. Alan listesinin sabit olması, T.C. no ya da sağlık bilgisi gibi alanların maile girmesini engeller (KVKK). Yanlış yazılan bir alanın öğrenciye `{isim}` olarak gitmesi de önlenir.

### K-175 · Son gün hatırlatması: bir kez, iki gün kala, yalnızca yüklemeyenlere

- **Karar:** Arka plan işi günde bir kez, `Email:ReminderTime`'dan (09:00) sonra çalışır. Son güne `ReminderDaysBefore` (2) gün kalan açık kategoriler için `DeadlineReminder` gönderimi yazar.
  - Alıcılar: kategoride seçili, kategorinin danışmanına hâlâ aktif atanmış ve kategoriye belge yüklememiş öğrenciler. Mail okul adresine gider.
  - Aynı gün açılmış kategoriye hatırlatma gitmez; açılış bildirimi zaten yeni gitmiştir.
  - Kategori başına bir kez gönderilir.
  - Hatırlatma danışmanın "Mailler" listesinde "Otomatik hatırlatma" olarak görünür.
- **Neden:** Sistem içi bildirimler maile kopyalanmaz; mail yalnızca son günü kaçırmamak için kullanılır (kullanıcı kararı). Tek hatırlatma gürültü yapmaz. Danışmanı değişen öğrenciye eski danışmanın kategorisi için mail gitmez (K-168 ile tutarlı).

### K-176 · KVKK: kayıtta içerik yok, mailler 365 gün saklanır

- **Karar:** İşlem kaydına `EmailSent` yazılır: öğrenci ve mail sayısı, adres seçimi, şablon ve alıcıların nasıl seçildiği. Konu ve metin yazılmaz. Şablon değişiklikleri maskelenir (`[AuditMasked]`). Uygulama günlüğüne yalnızca mail kimliği yazılır.
  - Doldurulmuş mail, öğrenci detayında gösterilmek için veritabanında tutulur. Gönderilmiş ve gönderilemeyen mailler 365 günden sonra silinir (`RetentionDays`); boşalan gönderim kayıtları da silinir.
  - SMTP şifresi repoya girmez (user-secrets / ortam değişkeni).
- **Neden:** Mail metni öğrenci hakkında kişisel bilgi içerebilir; işlem kaydı ve günlükler daha geniş kitleye açıktır (ilke 4). Danışmanın neyi ne zaman gönderdiğini görmesi gerekir, ama süresiz saklamaya gerek yoktur.

### K-177 · Mail gönderiminde süzgeç elle bağlanır (OpenAPI şeması bozulmasın)

- **Karar:** `POST /api/emails` ve `/preview` gövdede `EmailComposeRequest` alır. Süzgeç sorgu dizgesinden `TryUpdateModelAsync` ile `StudentListQuery`'ye bağlanır, eylem parametresi olarak bildirilmez.
- **Neden:** .NET OpenAPI, bir POST eylemindeki boş olabilir enum sorgu parametresini (`InfoFormStatus?`) paylaşılan enum şemasına `null` ekleyerek yansıtıyordu. Bu, web ve mobil tiplerini bozuyordu. Genel bir şema dönüştürücü denendi; meşru olarak boş olabilen 6 enum'u (kan grubu vb.) da etkilediği için bırakıldı. Elle bağlamada üretilen tiplerde yalnızca ekleme var.

---

### K-178 · Öğrenci yalnızca aktif danışmanına mail yazar; aynı kuyruk ve tablolar

- **Karar:** Öğrenci "Danışmanıma mail" ile aktif danışmanına yazar; alıcıyı sunucu bulur, öğrenci seçemez. Mail danışmanın OBİS'teki kurumsal adresine gider, "Yanıtla" öğrencinin okul adresidir. 8.7'nin kuyruk ve tabloları kullanılır: yeni tür `EmailKind.StudentToAdvisor` (gönderimin danışmanı alıcı, mesajın öğrencisi gönderen). Danışman ve bölüm başkanı bu mailleri öğrenci detayındaki "Mailler" kartında "Öğrenciden" rozetiyle görür; danışmanın "Gönderilenler" listesine girmez. Öğrenci son 24 saatte en fazla 5 mail gönderir. Alanlar (`{ad}` …) doldurulmaz.
- **Neden:** Hocanın isteği; ayrı tablo açmak veriyi bölerdi. `Kind` metin olarak tutulduğu için yeni değer migration gerektirmedi. Sınır kötüye kullanıma karşıdır.

### K-179 · Test yönlendirmesi: OBİS adresleri test kutusuna, kişisel adresler doğrudan

- **Karar:** `Email:TestRedirectTo` doluysa OBİS kaynaklı adreslere (öğrencinin okul adresi, danışmanın kurumsal adresi) giden mailler bu adrese gider, konunun başına `[Test → asıl alıcı]` yazılır. Kişinin kendi yazdığı kişisel adres (bilgi formu) yönlendirilmez. Kayıtta asıl alıcı kalır. Canlıda boştur.
- **Neden:** Sunumda gerçek SMTP (ör. Gmail) ile maillerin gerçek kutulara düştüğünü göstermek istendi. Sahte OBİS'teki adresler gerçek alan adında (`ogr.selcuk.edu.tr`, `selcuk.edu.tr`); yönlendirme olmadan gerçek kişilere mail gidebilirdi (ilke 5). Kişisel adres kişinin bilerek girdiği adres olduğu için doğrudan gider.

### K-180 · Gidecek adresler pencerede görünür; elle adres yalnızca tek öğrenciye

- **Karar:** Mail penceresi (web ve mobil) seçilen adres türüne göre her öğrencinin gidecek adres(ler)ini kaynağıyla (Okul / Kişisel) otomatik gösterir (`POST /api/emails/recipients`). Danışman tek öğrenciye yazarken "Adresi elle gir" ile adresi değiştirebilir: alan kayıtlı ilk adresle dolu gelir, mail yalnızca o adrese gider. Toplu ya da filtreli gönderimde elle adres 400 döner. Adres sunucuda denetlenir (tek, düz adres; alan adında nokta). Elle yazılan adres öğrencinin kayıtlı adreslerinden biriyse o kaynakla saklanır. `EmailMessages.IsPersonalAddress` yerine `AddressSource` (School / Personal / Manual) tutulur. Migration `AddEmailAddressSource` eski kayıtları dönüştürür. Elle adres test yönlendirmesine takılmaz. İşlem kaydına "elle girilen adres" yazılır, adresin kendisi yazılmaz.
- **Neden:** Danışman mailin nereye gideceğini görmeden gönderiyordu. Formu dolmamış ya da başka adres veren öğrenciye, sunumda da kendi adresine yazabilmesi istendi. Yanlış kişiye toplu mail gitme riski (KVKK) nedeniyle elle adres tek öğrenciyle sınırlandı. Listede doğru etiket için kaynak ayrı tutuldu; aynı bilgi iki sütunda olmasın diye eski sütun kaldırıldı.

---

## Aşama 9.1: Okul öğrenci API'sinin yeni sözleşmesi (2.1)

### K-181 · Danışman e-postasıyla tanınır; anahtarı "@" öncesi
- **Karar:** Servis sicil vermediği için `Advisors.StaffCode` e-postanın küçük harfli "@" öncesidir (`ekaraca`). 30 karakteri aşarsa senkronizasyon durur. Atamalar ve bölüm başkanı bu anahtarla bağlanır.
- **Neden:** Servis danışmanı e-postayla tanıyor (`danisman/{eposta}`). Personel e-postası tek alan adında olduğu için "@" öncesi tekildir; sütun ve migration değişmez.

### K-182 · Bölüm başkanı servisten; ayar yalnızca elle düzeltme için
- **Karar:** Başkan `ayarlar` ucundaki e-postadan bulunur. `Obis:DepartmentHeads` (birim kodu → e-posta) verilirse önceliklidir ve o bölümün danışmanlarından biri olmalıdır. Servisin başkanı danışman listesinde yoksa personel olarak eklenir.
- **Neden:** 7.1'deki 1 numaralı kırılma (başkan yok) servis tarafında çözüldü; ayar yalnızca okulun verisi gecikirse kullanılır.

### K-183 · OBS durum değerleri eşlenir; bilinmeyende senkronizasyon durur
- **Karar:** `OKUYOR` ve `AKTİF-BEKLEMELİ` → okuyor, `KAYIT DONDURMA` → kayıt dondurmuş, `…(GİDEN)` değişim programları, `ÖĞRENCİLİK HAKKI YOK` → kaydı silinmiş, `MEZUN`, `YATAY GEÇİŞ(GİDEN)`, `UZAKLAŞTIRMA`. Harf ve boşluk farkı önemsenmez. Bilinmeyen değerde senkronizasyon durur, hata mesajında değer yazılır (kişisel veri değildir). "Mezun olabilir" servis vermediği için her zaman hayır; AKTS ilerlemesi gösterilmeye devam eder. Cinsiyet ve okul türü saklanmaz.
- **Neden:** Belge listeyi "…" ile bitiriyor. Yanlış eşleme öğrenciyi sessizce pasife alabilirdi; durmak, eksik eşlemeyi görünür kılar. Tahmini "mezun olabilir" yanıltıcı olurdu. Kullanılmayan kişisel veri tutulmaz (KVKK, en az veri).

### K-184 · Test fabrikası geliştiricinin mail yönlendirmesinden etkilenmez
- **Karar:** Entegrasyon testlerinde `Email:TestRedirectTo` boşaltılır.
- **Neden:** user-secrets'taki sunum yönlendirmesi test ortamına da yükleniyor ve 5 mail testini düşürüyordu (8.8'den beri, kod hatası değil).

---

## Aşama 9.2: OBİS bağlantı ayarları panelden

### K-185 · Bağlantı ayarı veritabanında tek satır; yoksa ayar dosyası
- **Karar:** Adres, API anahtarı, birim kodları, bekleme ve zaman aşımı `ObisConnectionSettings` tablosunda (Id = 1) tutulur. Öncelik: panel kaydı → geliştirmede seçili kaynak → ayar dosyası. İstemci her istekte geçerli bağlantıyı sorar; kayıt hemen geçerli olur.
- **Neden:** Hoca adresin kodda ya da yalnızca ayar dosyasında kalmamasını, panelden değişmesini istedi. Kayıt yokken eski davranışın sürmesi mevcut kurulumları ve testleri bozmaz.

### K-186 · Bölüm başkanı ve sistem yöneticisi düzenler
- **Karar:** Sayfayı ve uçları yalnızca bölüm başkanı ve sistem yöneticisi kullanır. Bölüm başkanının yazabildiği yerlere (bölüm ayarları) OBİS bağlantısı eklendi.
- **Neden:** Hoca bölüm başkanını istedi. İlk kurulumda henüz bölüm başkanı olmaz (başkan senkronizasyonla gelir), bu yüzden sistem yöneticisi de düzenler. Sistem yöneticisi bu sayfada öğrenci verisi görmez.

### K-187 · Adres yalnızca izinli sunuculara (ayar dosyası), https
- **Karar:** `Obis:AllowedHosts` (üretim `tf.selcuk.edu.tr`) dışındaki sunucular reddedilir; https zorunlu (yalnızca localhost'ta http). "Bağlantıyı sına" da yalnızca izinli sunuculara gider.
- **Neden:** Kullanıcıların giriş şifreleri bu adrese gönderilir. Panelden rastgele adres girilebilseydi şifreler başka bir sunucuya yönlendirilebilirdi. Yol ve adres kod değişmeden panelden değişir, yeni sunucu yalnızca ayar dosyasıyla eklenir (kullanıcı seçimi).

### K-188 · API anahtarı şifreli, geri verilmez, işlem kaydına yazılmaz
- **Karar:** Anahtar Data Protection ile şifrelenir (`DataProtection:KeysDirectory` üretimde kalıcı klasör); panelde yalnızca "kayıtlı anahtar var" görünür, boş bırakılırsa korunur. Değişiklik `IAuditedEntity` ile kaydedilir, anahtar maskelenir. Yeni paket yok (Data Protection çerçevede).
- **Neden:** Anahtar gizli bilgidir; veritabanı yedeğinde ya da ekranda açık görünmemeli.

---

## Aşama 9.3: KVKK

### K-189 · Rıza vermeden sisteme girilmez; "özgür irade" çekincesi
- **Karar:** Öğrenci açık rıza maddelerinin, personel gizlilik taahhüdünün tümünü onaylamadan sisteme giremez (sunucu zorlar). Onay vermek istemeyen çıkış yapar.
- **Neden:** Kullanıcı seçimi; hoca danışmanların veriyi görebilmesi için iznin şart olmasını istedi.
- **Çekince:** KVKK'da açık rıza "özgür iradeyle" verilmelidir; hizmet rızaya bağlanırsa rızanın geçerliliği tartışılabilir (Kurul kararları). Önerimiz OBİS verisi ve danışmanlık kayıtlarını kanuni yükümlülüğe (m. 5/2-a, ç), yalnızca bilgi formu, sağlık, aile/gelir ve fotoğrafı rızaya dayandırmak ve rıza vermeyenin formu doldurmadan sistemi kullanabilmesiydi. Metinler bu ayrımı yine de yazar; hukuk birimi bu kararı gözden geçirmeli. Değiştirmek kolaydır: hesap kapısındaki zorunluluk kaldırılıp bilgi formu rızaya bağlanır.

### K-190 · Dört ayrı metin, madde madde onay
- **Karar:** Aydınlatma metni, öğrenci açık rıza metni, personel gizlilik taahhüdü ve çerez bilgilendirmesi ayrı dosyalardır; onay madde madde alınır (öğrenci 4, personel 2). Tek sürüm numarası (`Kvkk:NoticeVersion`, 4.0); herhangi bir metin değişince artırılır ve herkes yeniden onaylar.
- **Neden:** Aydınlatma bir bilgilendirmedir, rıza değildir; KVKK aydınlatma ile açık rızanın aynı metinde birleştirilmemesini ve rızanın konu bazında alınmasını ister. Tek sürüm, kullanıcıya tek ekran gösterir.

### K-191 · Rıza geçmişi ayrı tabloda, değiştirilmez
- **Karar:** `ConsentRecords` her onay ve geri almayı madde, sürüm ve zamanla tutar; satırlar güncellenmez. `AspNetUsers.KvkkConsentVersion` hızlı kapı kontrolü için kalır. Öğrenci OBİS'ten silinirse bağlantı boşalır, satır kalır.
- **Neden:** Rızanın ispatı veri sorumlusundadır; "ne zaman, hangi metne, hangi maddeye" sorusunun cevabı gerekir. Onam formu PDF'i bu kayıtların dökümüdür (ıslak imza yok).

### K-192 · Geri alma: rızaya dayanan veri hemen silinir, oturumlar kapanır
- **Karar:** Öğrenci rızasını geri alınca bilgi formu, burs satırları ve fotoğraf (dosya dahil) silinir, hesap yeniden onay bekler, tüm oturumlar kapanır. OBİS verisi ve görüşme notu, randevu, belge gibi danışmanlık kayıtları kalır. Personelin taahhüdü geri alınmaz (görev şartı; görevden ayrılma yönetim işidir).
- **Neden:** Rıza geri alınınca o rızaya dayanan işleme durmalıdır; danışmanlık kayıtları kanuni yükümlülüğe dayanır. Yanlışlıkla tıklanmasın diye onay penceresi ve `confirm: true` istenir.

### K-193 · Rıza durumu danışmana rozetle, ayrıntısız
- **Karar:** Öğrenci detayında yalnızca "verildi / bekleniyor / geri alındı" gösterilir (web ve mobil); madde ayrıntısı ve geçmiş yalnızca öğrencinin kendisinde.
- **Neden:** Danışman formun neden boş olduğunu anlamalı; daha fazlası gereksiz (en az yetki).

---

## Aşama 9.4: Toplantı eksikleri ve teknik düzeltmeler

### K-194 · Görüşme notunda "Diğer" konu başlığı
- **Karar:** `MeetingNotes` tablosuna isteğe bağlı, denetim kaydında maskelenen `TopicTitle` (en fazla 100 karakter) eklendi; `Topic == Other` iken zorunludur, başka konularda temizlenir. Tamamlanan "Diğer" randevusundan açılan nota başlık otomatik taşınır; web, mobil ve Excel çıktısında `"Diğer: <başlık>"` gösterilir (migration `AddMeetingNoteTopicTitleAndCategoryArchive`).
- **Neden:** Randevularda (8.1) açılan "Diğer" konu başlığı görüşme notlarına da taşındı; böylece danışman görüşmenin ne hakkında olduğunu zaman çizelgesi ve Excel çıktısında doğrudan görür.

### K-195 · Mail şablonlarında `{formDoluluk}` / `{formBos}` ve eksik form hatırlatma kısayolları
- **Karar:** Şablon yer tutucularına `{formDoluluk}` ve `{formBos}` eklendi; `builtin:bilgi-formu` şablonu güncellendi. Danışman için öğrenci listesinde `FormIncomplete=true` filtresiyle doğrudan açılan "Formu eksik olanlara mail", öğrenci detayındaki bilgi formu kartında ise tek tıkla "Hatırlatma maili gönder" düğmesi eklendi. Hazır "mezuniyet" şablonu eklenmedi; bunun için kullanıcının kendi şablonu oluşturma akışı (8.7) korundu.
- **Neden:** Hoca "formunun yüzde şu kadarı boş, şunu doldur" şeklinde doğrudan mail gönderilebilmesini istedi; mezuniyet ifadesi ise sabit şablon yerine kendi şablonuna örnekti.

### K-196 · Belge kategorileri: hazır "Ders kayıt formu", `"Diğer: <açıklama>"` ve gruplu danışman görünümü
- **Karar:** Danışman yeni kategori açarken hızlı seçim düğmeleri (`Ders kayıt formu`, `Staj defteri`, `Staj başvuru formu`, `Muafiyet dilekçesi`) sunar; demo verisinde de kapalı dönem örnek kategorisi olarak `"Ders kayıt formu"` oluşturulur. `"Diğer"` belgeleri listede `"Diğer: <açıklama>"` biçiminde gösterilir. Danışmanın "Tüm belgeler" görünümü belgeleri kategori ve türe göre gruplayarak ayırır ve tek tıkla kategori filtreleme sunar; `DocumentCategories.IsArchived` ile kapanmış kategoriler arşivlenebilir.
- **Neden:** Danışman ekranında tüm kategorilerin tek bir karışık tabloda görünmemesi ve `Ders kayıt formu` akışının tek tıkla açılabilmesi gerekiyordu.

### K-197 · İsteğe bağlı dönem/yıl sonu ZIP arşivi (otomatik sıfırlama yok)
- **Karar:** `GET /api/archive/summary`, `GET /api/archive/export` ve `POST /api/archive/archive-closed-categories` eklendi. Danışman ve bölüm başkanı diledikleri dönem ya da tüm dönemler için ZIP arşivi indirir (`ogrenciler.xlsx`, `gorusmeler.xlsx`, danışman için isteğe bağlı `eski-ogrenciler-kendi-notlarim.xlsx`, bölüm başkanı için `gorusme-saatleri.xlsx`, `belgeler/...` ve KVKK uyarılı `arsiv-bilgi.txt`). Eski danışanlarda en az yetki ilkesi gereği yalnızca danışmanın kendi yazdığı notlar dışa aktarılır. Hiçbir kayıt dönem sonunda otomatik silinmez veya sıfırlanmaz.
- **Neden:** Bazı danışmanlar yıl sonunda kayıtlarının sıfırlanmasını istemeyebilir; arşiv dışa aktarma ve kapanmış belge kategorilerini gizleme isteğe bağlı sunuldu.

### K-198 · Teknik düzeltmeler (demo seeder ve HTTP OBİS kaynağı)
- **Karar:** `DemoAppointmentSeeder`, `DemoDocumentSeeder`, `DemoMeetingNoteSeeder` ve `DemoNotificationSeeder` artık danışmanı hem `akaya@` hem `ayse.kaya@` önekiyle eşleştirir. `HttpObisDataSource` 2.1 ayarlarından güncel `ObisTerm` kaydını üretir ve yalnızca aktif/kayıtlı statüdeki (`AdvisorAssignmentRules.IsEnrolledStatus`) öğrenciler için açık danışman ataması ekler; `ObisSyncService.SyncAssignmentsAsync` içinde de savunma kontrolü bulunur.
- **Neden:** Önceki `9.1` entegrasyonunda `HttpObisDataSource` dönem üretmediği için düşük GANO uyarıları tetiklenemiyor ve mezun/kayıtsız öğrencilere açık atama açılabiliyordu; ayrıca demo verisi sahte OBİS servisiyle kullanıldığında danışmanı bulamıyordu.

## Salı revizyonu (PR #4–#9) sonrası düzeltmeler

### K-199 · Arşivde belge yetkisi: danışman kendi dönemi bitene kadar yüklenenleri görür
- **Karar (17 Ara 2026, grup oylaması):** Arşivdeki öğrencinin belgelerini son danışman tümüyle, önceki danışmanlar yalnızca kendi danışmanlık dönemlerinin bittiği günün sonuna kadar yüklenenleri görür ve indirir. Sonradan yüklenen belgenin adresi bilinse de 404 döner. Bölüm başkanı tüm belgeleri görür. (`StudentArchiveService`)
- **Neden:** PR #5 mezuniyetten sonra öğrencinin bütün belgelerini tüm eski danışmanlara açıyordu. Önceden eski danışman hiç belge göremiyordu, görüşme notlarında da yalnızca kendi yazdıklarını görüyordu. Seçenekler: yalnızca son danışman, kendi dönemine kadar olanlar (seçilen), herkes tümünü, hiç kimse. En az yetki ve KVKK.

### K-200 · Zorunlu randevu kutusunda görülen saat sunucuda denetlenir
- **Karar:** `POST /api/appointments/{id}/acknowledge` gövdesinde öğrencinin kutuda gördüğü tarih ve saat gelir. Danışman saati bu arada yeniden değiştirdiyse 409 döner, kutu yeni saatle yenilenir. Kapatılamayan pencerede Tab ve Shift+Tab odağı pencerenin içinde döndürür.
- **Neden:** Kutu açıkken danışman yeniden saat önerirse "Okudum, anladım" görülmemiş saati de okunmuş sayıyordu; klavyeyle arkadaki sayfaya geçilebiliyordu.

### K-201 · Bilgi formunda ülke boş bırakılamaz
- **Karar:** "Ailenizin yaşadığı ülke" listesinde boş seçenek yoktur, varsayılan Türkiye'dir.
- **Neden:** Ülke boş gönderilince sunucu (ülke sormayan mobil için) kayıtlı yurt dışı bilgisini koruyor, öğrenci ülkeyi boşalttığını sanırken eski ülke geri geliyordu.

### K-202 · Geliştirmede tek veri kaynağı: okulun test servisi (K-148'deki ObisMock'un ve 7.2'deki seçicinin yerine)
- **Karar (27 Ara 2026):** Ayrı çalışan sahte OBİS servisi (`OgrenciDanismanlik.ObisMock`) ve giriş ekranındaki kaynak seçici kaldırıldı. Geliştirmede veri `https://tf.selcuk.edu.tr/testapi`'den, birim `033001`'den gelir. Veritabanı adı ayardan verilir (`Database:Name = OgrenciDanismanlik_Okul`); böylece herkes eski sahte veriyle karışmayan temiz bir veritabanıyla başlar.
- **Yedek:** Uygulama içi `FakeObisDataSource` kalır (testler). Okul servisi kapalıyken `--launch-profile yedek` ile ayrı veritabanında kullanılır.
- **Neden:** Okul 2.1 sürümünde bölüm başkanını da verdiği için sahte servisin ek bir getirisi kalmadı; iki kaynak iki ayrı hesap listesi ve veritabanı demekti.
- **Bilinen sınır:** Giriş ve ilk açılış internete ve okulun servisine bağlıdır. Testler okula istek göndermez (`SchoolApiStub`).

### K-203 · OBİS bağlantısı ve senkronizasyonu yalnızca bölüm başkanında (K-186'nın yerine)
- **Karar (27 Ara 2026):** "OBİS bağlantısı" ve "OBİS senkronizasyonu" sayfaları ile uçları yalnızca bölüm başkanına açıktır; "senkronizasyon başarısız" bildirimi bölüm başkanı görünümüne gider. Sistem yöneticisi hesabı kaldırıldı (`Auth:SystemAdminEmails` boş). Rol kodda durur, hiçbir sayfası yoktur.
- **Neden:** Hoca API ayarını bölüm başkanında istedi; okulun verisinde sistem yöneticisi yok.
- **Sonuç:** İlk kurulumda bölüm başkanı henüz olmadığından ilk adres ayar dosyasından okunur.

### K-204 · Örnek kayıtlar öğrencinin durumuna göre, ilk açılışta yazılır
- **Karar (27 Ara 2026):** Geliştirmede API'nin ilk açılışı tabloları kurar, okulun verisini çeker ve örnek not, randevu, müsaitlik, belge ve bildirimleri iki danışmana yazar: hızlı girişteki danışman ve bölüm başkanı. Metin öğrencinin sınıfına, GANO'suna ve durumuna göre seçilir (ör. "GANO sınırın altında" notu yalnızca eşiğin altındaki öğrenciye; öyle biri yoksa yazılmaz). Hızlı giriş kişileri ayardadır ve yalnızca tercihtir.
- **Neden:** Okulun verisi değişebilir; koda gömülü kişi ve metin yanlış bilgi gösterirdi. GANO uyarılarını örnek kayıtlar değil, sistem hesaplar.
- **Bilinen sınır:** Yalnızca tablolar boşken çalışır; canlıda kapalıdır (`DemoUsers:Enabled`).

### K-205 · Mobil uygulama kaldırıldı, tek istemci web
- **Karar (27 Ara 2026):** `mobile/` klasörü (Expo) ve mobil belgeler kaldırıldı. Öğrenci ve danışman telefonda da web arayüzünü tarayıcıdan kullanır. Senaryo 3 web üzerinden anlatılır.
- **Neden:** Mobil uygulama ders için istenmemişti; her özelliğin iki istemcide yapılması ve denenmesi ekibe ek iş yüküydü.
- **Sonuç:** API ve veritabanı değişmedi. Refresh token'ı gövdede taşıyan giriş yolu, tarayıcı dışı istemciler (kabul betiği, API denemesi) için kaldı. Önceki adım planlarında ve kararlarda geçen "mobil" ifadeleri o günkü durumu anlatır; kod Git geçmişindedir.

---

## Sonraki adımlara bırakılanlar

| Konu | Adım |
| --- | --- |
| Müsaitlikte belirli bir günü kapatma (izin, toplantı) | ileride |
| Mail: HTML ve ek dosya; öğrencinin mail geçmişini görmesi; Zimbra SMTP bilgisinin Bilgi İşlem'den alınması (8.7) | ileride |
| Belgelerde virüs taraması ve saklama süresi (arşiv 8.6'da) | ileride |
| Gerçek OBİS bağlantısı: Bilgi İşlem erişimi gelince `HttpObisDataSource`'un adresi/sözleşmesi uyarlanır ya da yeni bir `IObisDataSource` yazılır (`Obis:Source`) | ileride |
| Web'de fotoğraf kırpma (5.6) | ileride |
| Burs satırında düzenleme (şimdilik sil + yeniden ekle) | ileride |
| Web testlerinde ara sıra düşen `students` / `notifications` testleri (zamanlamaya bağlı, 5.1 öncesinde de var) | ileride |
| Birden çok sunucuda çalıştırılırsa senkronizasyon kilidinin veritabanına taşınması (K-103) | ileride |
| Canlıdan önce: Bilgi İşlem'den OBİS kimlik doğrulama ucunun adresi/sözleşmesi (okulun canlı `/api` servisinde `hesap/dogrula` yok) (K-116) | ileride |
