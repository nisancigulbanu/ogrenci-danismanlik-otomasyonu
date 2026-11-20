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
| K-22 | Elle yapılan atama OBİS senkronizasyonunda korunur | 2.2 | Raporda yoktu |
| K-23 | Toplu atama: hepsi ya da hiçbiri | 2.2 | Raporda yoktu |
| K-24 | Atama geçmişini yalnızca bölüm yetkilisi görür | 2.2 | Raporda yoktu |
| K-25 | Kime atama yapılabilir | 2.2 | Raporda yoktu |
| K-26 | Tekli ve toplu atama aynı işlem | 2.2 | Rapordan |
| K-27 | Sahte veride danışmansız yeni öğrenciler | 2.2 | Rapordan |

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

### K-5 · Giriş: kullanıcı adı/şifre + JWT; SSO sonraya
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

### K-7 · Hesap kurulum sırası: önce şifre, sonra KVKK onayı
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
  - GANO risk eşiği (2.00) şimdilik sabit; 2.3'te yönetici ayarından gelecek.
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

## Sonraki adımlara bırakılanlar

| Konu | Adım |
| --- | --- |
| "Danışmanınız değişti" bildirimi (atama servisinde kancası hazır) | 3.3 |
| Randevu iptali, "tamamlandı / gelmedi" işaretlemesi | 3.1 |
| Öğrencinin web ekranları (paylaşılan notların API'si hazır) | 3.4 |
| Uyarı eşiklerinin yönetici ayarından gelmesi | 2.3 |
| Gece senkronizasyon görevi, gerçek OBİS bağlantısı | 4.2 |
