# Öğrenci Danışmanlık Otomasyonu – Proje Raporu

Hazırlayan: 233311033 - Gülbanu Nişanci

## 1. Giriş ve Amaç

Öğrenci Danışmanlık Otomasyonu, akademik danışmanların öğrencilerine ait bilgileri tek bir çatı altında güvenli, düzenli ve kolay erişilebilir biçimde takip edebilmesi ve danışmanlık sürecini yönetebilmesi için tasarlanan bir bilgi sistemidir. Sistem bir **web uygulaması** ve bir **mobil uygulama** olarak iki istemciyle sunulacak; her iki istemci de aynı sunucu uygulamasını ve aynı veritabanını kullanacaktır.

Sistemin temel amacı, danışmanlık sürecinin yürütülmesini kolaylaştırmaktır. Bu sistem sayesinde:

- Danışmanlar kendilerine atanmış öğrencilerin akademik ve iletişim bilgilerine tek ekrandan ulaşabilecektir.
- Danışmanlık görüşmeleri tarih, konu ve alınan kararlarla birlikte kayıt altına alınabilecek, geçmiş görüşmelere kolayca dönülebilecektir. Danışman değiştiğinde yeni danışman bu geçmişi görebilecektir.
- Akademik risk taşıyan öğrenciler (düşük not ortalaması, devamsızlık sınırına yaklaşma, ders tekrarı) sistem tarafından otomatik olarak tespit edilip danışmana gösterilecektir.
- Danışmanlar, öğrencinin mezun olabilmesi için müfredata göre eksik kalan derslerini görebilecektir.
- Öğrenciler danışmanlarından uygun saatlere randevu alabilecek ve belge iletebilecektir.
- Öğrenciler ve danışmanlar bu işlemleri hem bilgisayardan hem de telefonlarından yapabilecektir.
- Yöneticiler danışman-öğrenci eşleştirmelerini ve kullanıcı yetkilerini kolayca yönetebilecektir.

Bu rapor; ön araştırma bulgularını, projenin kapsamını ve gereksinimlerini, üniversite Bilgi İşlem Daire Başkanlığı'ndan ihtiyaç duyulacak veri ve erişimleri, sistem mimarisini, teknoloji tercihini, veritabanı tasarımını ve geliştirme sırasını ortaya koymaktadır.

## 2. Ön Araştırma: Üniversitenin Mevcut Altyapısı

Teknoloji tercihini ve entegrasyon yöntemini belirleyebilmek için üniversitenin halka açık sistemleri ve belgeleri incelenmiştir. Öğrenci Bilgi Sistemi'nin (OBİS) ASP.NET ile geliştirildiğine dair güçlü işaretler bulunmaktadır; giriş sayfasında yalnızca ASP.NET'e özgü dosya türleri ve adres yapıları kullanılmaktadır. Bu nedenle okulun izin verdiği teknolojiler arasından, üniversite altyapısıyla aynı ekosistemde olan ASP.NET Core + MSSQL tercih edilmiştir. Bilgi İşlem Daire Başkanlığı'nın 2023 iç değerlendirme raporunda web servislerin de sunulan hizmetler arasında yer alması, öğrenci verilerine web servis üzerinden erişilebileceğini göstermektedir. Kurumsal e-posta altyapısı ise Zimbra'dır.

Kullanılan veritabanı sistemi, web servislerin türü ve merkezi bir giriş altyapısı olup olmadığı dışarıdan öğrenilemediği için Bilgi İşlem'e sorulacaktır (Bölüm 8.4).

## 3. Projenin Kapsamı

Bu raporda kapsam, sistemin temel işleyişini eksiksiz gösterecek bir ilk sürüme odaklanmaktadır. Sistemde yer alacak özellikler:

- Öğrenci, danışman ve yönetici rolleriyle kullanıcı girişi ve yetkilendirme
- Web arayüzü (masaüstü ve mobil tarayıcılara uyumlu)
- Mobil uygulama (Android ve iOS)
- Öğrenci temel ve akademik bilgilerinin görüntülenmesi (OBİS'ten salt okunur olarak; erişim alınana kadar örnek veriyle)
- Danışman-öğrenci atama ve değiştirme işlemleri
- Danışmanlık görüşmesi kaydı oluşturma, düzenleme ve geçmiş görüntüleme
- Randevu sistemi: danışmanın müsait saatlerini tanımlaması, öğrencinin randevu talep etmesi, danışmanın onaylaması
- Belge yükleme: öğrencinin dilekçe, staj belgesi vb. iletmesi, danışmanın inceleyip durumunu güncellemesi
- Kural tabanlı erken uyarı (not ortalaması, devamsızlık, ders tekrarı eşikleri) ve danışmanın elle takip işareti koyabilmesi
- Müfredata göre mezuniyet için eksik derslerin gösterilmesi
- Sistem içi bildirimler
- Öğrenci arama, filtreleme ve listeleme
- Bilgi İşlem verisini okuyacak entegrasyon katmanı
- İşlem kayıtları (kim, hangi veriye, ne zaman erişti)

## 4. Kullanıcı Rolleri ve Yetkiler

| Rol | Açıklama | Temel yetkiler | Kullanacağı istemci |
| --- | --- | --- | --- |
| Öğrenci | Danışmanlık hizmeti alan kullanıcı | Kendi akademik özetini, danışman bilgisini ve kendisiyle paylaşılan görüşme özetlerini görüntüler; randevu talep eder; belge yükler | Ağırlıklı mobil, web |
| Danışman | Akademik personel | Yalnızca kendisine atanmış öğrencileri görür; görüşme kaydı ekler/düzenler; randevu taleplerini yönetir; belgeleri inceler; uyarıları takip eder | Ağırlıklı web, mobil |
| Yönetici (Bölüm yetkilisi) | Bölüm başkanlığı / sorumlu personel | Danışman-öğrenci atamalarını yönetir; kullanıcı hesaplarını yönetir; uyarı eşiklerini ve müfredatı ayarlar | Web |
| Sistem yöneticisi | Teknik sorumlu | Sistem ayarları, yedekleme, log izleme, veri senkronizasyonu yönetimi | Web |

Temel ilke: her kullanıcı yalnızca görevi için gerekli olan veriye erişir (en az yetki ilkesi). Yönetim işlemleri yalnızca web arayüzünde yer alacak, mobil uygulama öğrenci ve danışmanın günlük işlemlerine odaklanacaktır.

## 5. Temel Tasarım İlkesi: Resmi Veri ile Danışmanlık Verisinin Ayrılması

Öğrencilerin resmi bilgilerinin sahibi OBİS'tir; bu proje o bilgileri **okur** ve üzerine danışmanlığa özgü veriyi ekler. Proje OBİS'e hiçbir zaman veri yazmaz. Bu ayrım hem hangi verinin izin gerektirdiğini netleştirir hem de projenin Bilgi İşlem erişimini beklemeden geliştirilebilmesini sağlar.

| Veri | Kaynak | İzin gerekir mi? |
| --- | --- | --- |
| Öğrenci kimlik ve birim bilgileri, sınıf | OBİS | Evet |
| Not ortalamaları, transkript, dönem dersleri | OBİS | Evet |
| Devamsızlık bilgisi | OBİS | Evet |
| Danışman-öğrenci eşleşmesi | OBİS'te varsa OBİS, yoksa projenin yönetici paneli | OBİS'ten alınacaksa evet |
| Akademik takvim ve müfredat | Üniversitenin web sitesi (kamuya açık) | Hayır |
| Görüşme notları, randevular, belgeler | Projenin veritabanı | Hayır |
| Uyarı kuralları ve uyarı kayıtları | Projenin veritabanı (OBİS verisinden hesaplanır) | Kuralların kendisi için hayır |
| Erişim ve işlem logları | Projenin veritabanı | Hayır |

Arayüzde de bu ayrım görünür olacaktır: öğrenci detay ekranının üst kısmında OBİS'ten gelen salt okunur bilgiler, alt kısmında danışmanlık kayıtları yer alacaktır.

## 6. Gereksinim Analizi

### 6.1 İşlevsel gereksinimler

| No | Gereksinim |
| --- | --- |
| F1 | Kullanıcı sisteme kullanıcı adı/şifre ile (Bilgi İşlem izin verirse kurumsal hesabıyla) giriş yapabilmelidir; web ve mobil uygulamada aynı hesap geçerli olmalıdır. |
| F2 | Sistem, kullanıcının rolüne göre farklı menü ve yetkiler sunmalıdır. |
| F3 | Danışman, kendisine atanmış öğrencilerin listesini görebilmelidir. |
| F4 | Danışman, öğrenci adı, numarası, sınıfı, not ortalaması veya risk durumuna göre arama ve filtreleme yapabilmelidir. |
| F5 | Öğrenci detay sayfasında kimlik bilgileri, dönem bilgileri, dönem ortalamaları, alınan dersler, devamsızlık durumu ve danışmanlık geçmişi görüntülenebilmelidir. |
| F6 | Danışman, görüşme kaydı (tarih, görüşme türü, konu, özet, alınan karar, sonraki adım) ekleyebilmeli ve düzenleyebilmelidir; her kaydın öğrenciyle paylaşılıp paylaşılmayacağını belirleyebilmelidir. |
| F7 | Sistem, yöneticinin belirlediği eşiklere göre (örn. GANO < 2.00, devamsızlık sınırına bir hafta kala, aynı dersin ikinci tekrarı) otomatik uyarı üretmelidir; danışman ayrıca elle takip işareti koyabilmelidir. |
| F8 | Sistem, öğrencinin aldığı dersleri bölüm müfredatıyla karşılaştırarak mezuniyet için eksik kalan zorunlu dersleri göstermelidir. |
| F9 | Danışman müsait olduğu zaman dilimlerini tanımlayabilmeli; öğrenci bu dilimlerden randevu talep edebilmeli; danışman talebi onaylayabilmeli, reddedebilmeli veya başka saat önerebilmelidir. |
| F10 | Öğrenci belge (PDF/JPG/PNG, belirlenen boyut sınırında) yükleyebilmeli; danışman belgeyi görüntüleyip "incelendi" veya "düzeltme istendi" olarak işaretleyebilmelidir. |
| F11 | Yönetici, danışman-öğrenci eşleştirmelerini toplu veya tek tek yapabilmeli ve değiştirebilmelidir; değişiklik geçmişi tutulmalıdır. |
| F12 | Sistem; randevu, belge durumu ve uyarılar için sistem içi bildirim üretmelidir. |
| F13 | Öğrenci ve danışman bilgileri Bilgi İşlem kaynaklarından periyodik olarak güncellenebilecek yapıda olmalıdır. |
| F14 | Tüm kritik işlemler (giriş, öğrenci kaydı görüntüleme, kayıt değişikliği) loglanmalıdır. |

### 6.2 İşlevsel olmayan gereksinimler

- **Güvenlik:** Şifreler hash'lenerek saklanmalı, tüm iletişim HTTPS üzerinden yapılmalı, yetki kontrolü sunucu tarafında yapılmalıdır.
- **Kişisel verilerin korunması:** Sistem KVKK ilkelerine (veri minimizasyonu, amaçla sınırlılık, erişim kontrolü) uygun tasarlanmalıdır.
- **Performans:** Öğrenci listeleri ve arama sonuçları birkaç saniye içinde gelmelidir; sayfalama kullanılmalıdır.
- **Kullanılabilirlik:** Arayüz sade olmalı, teknik bilgisi olmayan bir danışman ek eğitim almadan kullanabilmelidir.
- **Platform tutarlılığı:** Web ve mobil uygulama aynı iş kurallarını ve aynı veriyi kullanmalıdır.
- **Güvenilirlik ve yedekleme:** Veritabanı düzenli olarak yedeklenmelidir.
- **Genişletilebilirlik:** Sisteme ileride yeni özellikler, roller veya bölümler mevcut yapı bozulmadan eklenebilmelidir.
- **Sürdürülebilirlik:** Kod okunabilir ve belgelenmiş olmalı, katmanlı mimari kullanılmalıdır.

## 7. Kullanıcı Senaryoları

### Senaryo 1: Danışmanın giriş yapması ve öğrencilerini görmesi

1. Danışman web arayüzünden veya mobil uygulamadan giriş yapar.
2. Sistem kimliği doğrular ve rolünü belirler.
3. Danışman ana panelde öğrenci sayısını, dikkat gerektiren öğrencileri, bekleyen randevu taleplerini ve yaklaşan randevuları görür.
4. Arama kutusu veya filtrelerle istediği öğrenciye ulaşır.

### Senaryo 2: Danışmanlık görüşmesinin kaydedilmesi

1. Danışman, öğrencisini listeden seçerek detay sayfasını açar.
2. Üst bölümde öğrencinin OBİS'ten gelen bilgilerini (not ortalaması, dersler, devamsızlık, eksik dersler), alt bölümde geçmiş görüşmeleri inceler.
3. "Not ekle" butonuna basar; tarih, görüşme türü, konu, özet ve alınan kararı girer; notun öğrenciyle paylaşılıp paylaşılmayacağını seçer.
4. Gerekirse takip işareti koyar ve sonraki görüşme tarihi belirler.
5. Kaydeder; sistem kaydı log'lar ve görüşme geçmişine ekler.

### Senaryo 3: Öğrencinin mobil uygulamadan randevu alması

1. Öğrenci mobil uygulamaya giriş yapar.
2. Danışmanının adını ve iletişim bilgisini görür, "Randevu al" ekranını açar.
3. Danışmanın o haftaki müsait saatlerinden birini seçer; görüşme türünü (yüz yüze/online) ve konusunu girer, talebi gönderir.
4. Danışman talebi web panelinde veya mobil uygulamada görür; onaylar ya da yeni saat önerir.
5. Öğrenci, talebinin sonucunu uygulamadaki bildirimlerinde görür.

### Senaryo 4: Öğrencinin belge iletmesi

1. Öğrenci "Belgelerim" ekranında belge türünü seçer (örn. staj belgesi) ve dosyayı yükler.
2. Sistem dosya türünü ve boyutunu kontrol eder, belgeyi kaydeder ve danışmana bildirim oluşturur.
3. Danışman belgeyi inceler; "incelendi" veya açıklamalı olarak "düzeltme istendi" olarak işaretler.
4. Öğrenci belgenin durumunu takip eder.

### Senaryo 5: Yöneticinin danışman atamasını yapması

1. Yönetici, atama ekranını açar.
2. Danışmanı atanmamış öğrenciler listelenir (yeni kayıt olan öğrenciler dahil).
3. Yönetici öğrencileri toplu seçip bir danışmana atar; sistem danışmanın mevcut öğrenci sayısını gösterir.
4. Danışman değişikliği gerekiyorsa mevcut atama kapatılır, yeni atama yapılır; eski danışmanlık kayıtları yeni danışmana görünür biçimde korunur.

### Senaryo 6: Riskli öğrencilerin otomatik tespiti

1. Veri güncellemesi sonrası sistem, OBİS verisini uyarı kurallarına göre değerlendirir.
2. Kurala takılan öğrenci için uyarı kaydı oluşturulur ve danışmanın panelinde gösterilir.
3. Danışman "dikkat gerektiren öğrenciler" listesinden öğrencilerle görüşme planlar.
4. Görüşme yapıldıkça uyarı "görüşüldü" olarak işaretlenir.

### Senaryo 7: Verilerin Bilgi İşlem'den güncellenmesi

1. Sistem, belirlenen aralıkla (örneğin her gece) Bilgi İşlem kaynağına bağlanır.
2. Yeni ve değişen öğrenci, ders, devamsızlık ve danışman kayıtları çekilir.
3. Veriler doğrulanır, yerel veritabanına eklenir veya güncellenir.
4. Başarısız bir güncelleme olursa hata log'lanır, sistem yöneticisine bildirilir ve mevcut veri korunur.

## 8. Veri Kaynakları ve Bilgi İşlem Entegrasyonu

Sistemin gerçek öğrenci verisiyle çalışabilmesi için Bilgi İşlem Daire Başkanlığı'ndan erişim talep edilmesi planlanmaktadır. Bu bölüm, hangi verilere neden ihtiyaç duyulduğunu, bu verilerin nereden ve nasıl alınabileceğini açıklar.

### 8.1 Bilgi İşlem'den talep edilecek veriler

Veri minimizasyonu ilkesi gereği yalnızca danışmanlık sürecinin yürütülmesi için gerekli veriler talep edilecektir. Tüm erişimler **salt okunur** olarak istenecektir.

| Veri grubu | Alanlar | Kullanım amacı | Öncelik |
| --- | --- | --- | --- |
| Öğrenci kimlik ve birim bilgisi | Öğrenci numarası, ad, soyad, fakülte, bölüm, sınıf, öğrenim durumu (aktif/dondurulmuş/mezun) | Öğrenci kaydının oluşturulması ve listelenmesi | Zorunlu |
| İletişim bilgisi | Kurumsal e-posta | Kullanıcı hesabıyla eşleştirme ve iletişim | Zorunlu |
| Danışman bilgisi | Sicil/kullanıcı kodu, ad, soyad, unvan, bölüm, kurumsal e-posta | Danışman hesaplarının oluşturulması | Zorunlu |
| Danışman-öğrenci eşleşmesi | Hangi öğrencinin hangi danışmana atandığı, atama tarihi | Danışmanın yalnızca kendi öğrencilerini görmesi | Zorunlu (OBİS'te tutuluyorsa) |
| Akademik durum özeti | GANO, dönem ortalamaları (DNO), toplam AKTS/kredi, akademik durum | Risk takibi ve görüşme hazırlığı | Zorunlu |
| Ders kayıtları ve transkript | Dönem, ders kodu, ders adı, kredi, harf notu, kayıt durumu, tekrar bilgisi | Ders planlaması, ders tekrarı uyarısı, eksik ders takibi | Zorunlu |
| Devamsızlık | Ders bazında devamsızlık sayısı ve sınırı | Devamsızlık uyarısı | İsteğe bağlı (tutuluyorsa) |

Not: TC kimlik numarası, adres, telefon, sağlık bilgisi ve benzeri hassas veriler projede kullanılmayacak ve talep edilmeyecektir.

### 8.2 Kamuya açık kaynaklardan alınacak veriler

Bazı veriler kişisel veri içermediği ve üniversitenin web sitesinde zaten yayımlandığı için Bilgi İşlem'den talep edilmeyecektir:

| Veri | Kaynak | Sisteme aktarılma şekli |
| --- | --- | --- |
| Akademik takvim (dönem başlangıç/bitiş, sınav ve ders kayıt tarihleri) | Üniversite web sitesi, Öğrenci İşleri sayfası | Yönetici tarafından dönem başında sisteme girilir |
| Ders planı / müfredat | Bölüm web sitesi ve ders bilgi paketi | Yönetici tarafından sisteme girilir veya içe aktarılır |

### 8.3 Veri erişim yöntemi seçenekleri

| Yöntem | Açıklama | Avantaj | Dezavantaj |
| --- | --- | --- | --- |
| 1. Web servis / API (REST veya SOAP) | Sistem, Bilgi İşlem'in sunduğu servisten veriyi çeker | Güncel veri, düzenli ve güvenli erişim | Servisin mevcut olması ve belgelenmesi gerekir |
| 2. Salt okunur veritabanı erişimi / view | Bilgi İşlem, sadece gerekli alanları içeren bir view açar | Hızlı ve esnek sorgulama | Doğrudan veritabanı erişimi için güvenlik izni gerekir |
| 3. Periyodik dosya aktarımı (CSV/Excel) | Bilgi İşlem belirli aralıkla dosya sağlar, sistem dosyayı içeri aktarır | İzni en kolay alınabilecek yöntem | Veri anlık değildir, manuel adım gerekebilir |
| 4. Bağımsız çalışma | Veriler yönetici tarafından sisteme girilir/içe aktarılır | Dış bağımlılık yoktur | Veri çift yönetilir, güncellik sorunu oluşur |

Öncelikli tercih web servis/API'dir. Bu mümkün değilse sırasıyla salt okunur view, dosya aktarımı ve bağımsız çalışma modeli değerlendirilecektir.

### 8.4 Bilgi İşlem'e sorulacak teknik sorular

**Veri erişimi**
- Öğrenci sisteminin dışarıya açılabilen bir web servisi mevcut mu? REST mi SOAP mu, veri formatı JSON mu XML mi? Servis dokümantasyonu paylaşılabilir mi?
- Servis erişimi için hangi yetkilendirme yöntemi kullanılıyor (API anahtarı, token, kullanıcı adı/şifre)?
- Doğrudan veritabanı erişimi gerekirse salt okunur kullanıcı veya yalnızca gerekli alanları içeren bir view açılabilir mi? Veritabanı sistemi nedir?
- Danışman-öğrenci eşleşmesi ve devamsızlık bilgisi OBİS'te tutuluyor mu?
- Veri hangi sıklıkla güncellenmeli ve serviste istek sayısı sınırı var mı?

**Kimlik doğrulama**
- Üniversitede kullanıcıların tek bir hesapla birden fazla sisteme giriş yapabildiği merkezi bir giriş altyapısı var mı? Varsa dış bir uygulama bu altyapıya bağlanabilir mi?

**Ağ ve barındırma**
- Servise erişim IP ile kısıtlı mı? Uygulama sunucusunun IP adresinin izinli listeye eklenmesi veya VPN tanımlanması gerekir mi?
- Uygulama okulun sunucusunda barındırılabilir mi? Alan adı ve SSL sertifikası sağlanabilir mi?
- Mobil uygulama kampüs dışından da kullanılacağı için uygulama sunucusunun internete açılmasına izin verilir mi?

**Test ve yasal süreç**
- Geliştirme ve test aşamasında kullanılmak üzere anonimleştirilmiş/örnek veri sağlanabilir mi?
- Kişisel verilerin işlenmesi için hangi izin, taahhüt veya protokol belgelerine ihtiyaç var?

### 8.5 Ağ ve IP düzeni

Sistemde iki ayrı bağlantı bulunmaktadır:

- **Sunucu ile Bilgi İşlem arasındaki bağlantı:** OBİS'e yalnızca projenin sunucusu bağlanacaktır; kullanıcıların bilgisayarları ve telefonları OBİS'e hiçbir zaman doğrudan erişmeyecektir. Sunucuya sabit bir IP adresi verilecek ve Bilgi İşlem yalnızca bu IP adresinden gelen isteklere izin verecektir. Servise erişim bilgileri (şifre, anahtar) yalnızca sunucuda saklanacaktır.
- **Kullanıcılar ile sunucu arasındaki bağlantı:** Web sitesi ve mobil uygulama yalnızca projenin kendi sunucusuyla, şifreli (HTTPS) bağlantı üzerinden konuşacaktır. Mobil uygulama kampüs dışından da kullanılacağı için bu sunucunun internetten erişilebilir olması gerekmektedir.

Bu düzen sayesinde Bilgi İşlem'in sistemleri internete açılmaz; Bilgi İşlem'in yalnızca tek ve bilinen bir sunucuya güvenmesi yeterli olur.

### 8.6 Entegrasyon akışı

1. Senkronizasyon servisi zamanlanmış bir görev olarak çalışır (örneğin her gece).
2. Bilgi İşlem kaynağına yetkili kimlikle ve izinli IP üzerinden bağlanır.
3. Öğrenci, danışman, ders, devamsızlık ve eşleşme verilerini çeker.
4. Gelen veriyi doğrular (zorunlu alanlar, tekrar eden kayıtlar, format hataları).
5. Yerel veritabanında yeni kayıtları ekler, değişenleri günceller, ilişkisi kopan kayıtları pasife alır.
6. Uyarı kurallarını güncel veriyle yeniden değerlendirir ve gerekli uyarıları üretir.
7. İşlem sonucunu log'lar; ekranda "son güncelleme" zamanı gösterilir.
8. Hata durumunda sistem yöneticisine bildirim oluşturur ve mevcut veri korunur.

### 8.7 Test ve geliştirme verisi

Geliştirme sürecinde gerçek öğrenci verisi kullanılmayacaktır. Bilgi İşlem'den anonimleştirilmiş örnek veri talep edilecek; bu mümkün değilse gerçekçi sahte veriler otomatik üretilecektir. Gerçek veriye geçiş, sistem testleri tamamlandıktan ve gerekli izinler alındıktan sonra yapılacaktır.

## 9. Sistem Mimarisi

Sistem üç parçadan oluşacaktır: kullanıcıların gördüğü **web sitesi ve mobil uygulama**, tüm kuralların çalıştığı **sunucu** ve verilerin tutulduğu **veritabanı**. Web sitesi ve mobil uygulama aynı sunucuya bağlanacağı için "danışman yalnızca kendi öğrencisini görür" gibi kurallar tek bir yerde yazılacak ve iki uygulamada da aynı şekilde geçerli olacaktır.

> Web sitesi / Mobil uygulama → Sunucu → Veritabanı\
> Sunucu → Bilgi İşlem (OBİS verisi)

Sunucunun OBİS'ten veri çeken kısmı ayrı bir bileşen olarak yazılacaktır. Bilgi İşlem erişimi alınana kadar bu bileşen örnek veriyle çalışacak, erişim alındığında yalnızca bu bileşen değiştirilecektir. Böylece proje, Bilgi İşlem'den gelecek izni beklemeden geliştirilebilecektir.

## 10. Teknoloji Seçimi

| Alan | Teknoloji | Neden |
| --- | --- | --- |
| Sunucu | ASP.NET Core Web API | Okulun izin verdiği seçeneklerden biridir ve üniversitenin öğrenci bilgi sistemiyle aynı ekosistemdedir; bu, Bilgi İşlem'in barındırma ve entegrasyonunu kolaylaştırır. Web ve mobil uygulamanın ortak kullanacağı API'yi ve rol bazlı yetkilendirmeyi hazır sunar. |
| Veritabanı | MSSQL | Öğrenci, danışman, ders ve görüşme verileri birbirine bağlı (ilişkisel) bir yapıdadır; MSSQL bu yapıya uygundur ve ASP.NET Core ile birlikte kullanılır. |
| Web arayüzü | React | Yaygın ve iyi belgelenmiş bir arayüz kütüphanesidir; mobil uygulamayla aynı mantıkta geliştirilir. |
| Mobil uygulama | React Native (Expo) | React ile aynı mantık ve dili kullanır; tek koddan hem Android hem iOS uygulaması üretilir. |

## 11. Veritabanı Tasarımı (Taslak)

Veritabanı, okunabilirlik için üç şema hâlinde gösterilmiştir. Kutular tabloları, çizgiler tablolar arasındaki ilişkileri gösterir (PK: birincil anahtar, FK: başka bir tabloya bağlanan alan).

**Şema 1 – Öğrenci ve akademik veriler**

![Öğrenci ve akademik veriler](veritabani_1_ogrenci_akademik.png)

**Şema 2 – Görüşmeler ve randevular**

![Görüşmeler ve randevular](veritabani_2_gorusme_randevu.png)

**Şema 3 – Belgeler, uyarılar, bildirimler ve loglar**

![Belgeler, uyarılar, bildirimler ve loglar](veritabani_3_belge_uyari_bildirim.png)

Öğrenciler, Danışmanlar, Dersler, OgrenciDersKayitlari ve devamsızlık bilgileri OBİS'ten gelir ve sistem tarafından değiştirilmez. Donemler ve MufredatDersleri okulun web sitesinden yönetici tarafından girilir. Diğer tablolar projenin kendi verisidir.

Önemli ilişkiler:

- Bir öğrencinin zaman içinde birden fazla danışman ataması olabilir, ancak aynı anda yalnızca bir aktif ataması olur.
- Bir öğrencinin birden fazla görüşmesi, randevusu, belgesi ve uyarısı olabilir.
- Öğrenci ile ders arasındaki ilişki dönem bazlıdır; bir öğrenci birçok ders, bir ders de birçok öğrenci tarafından alınır.
- Eksik dersler, öğrencinin aldığı dersler MufredatDersleri tablosuyla karşılaştırılarak bulunur.
- Yüklenen dosyalar veritabanında değil sunucuda tutulur; veritabanında yalnızca dosya bilgisi saklanır.

Tablolar, aynı bilginin birden fazla yerde tekrar edilmeyeceği şekilde (normalize) tasarlanmıştır. Bir ekranda birden fazla tablodan gelen bilgi gerektiğinde (örneğin öğrenci listesinde öğrenci bilgisi ile son görüşme tarihinin birlikte gösterilmesi) bu bilgiler sorgu sırasında birleştirilir; veri kopyalanmaz. Bunun tek bilinçli istisnası OBİS verilerinin yerel kopyasıdır: bu veriler her sorguda Bilgi İşlem'e gitmemek için sistemde tutulur ve gece senkronizasyonuyla güncel kalır.

## 12. Arayüz Tasarımı

Projenin ilk aşamasında, sistemin işleyişini en iyi anlatan altı ekranın tasarımı hazırlanmıştır:

| Ekran | Kullanıcı | İçerik |
| --- | --- | --- |
| Giriş | Tümü | Kullanıcı adı/şifre girişi; Bilgi İşlem entegrasyonu sonrası etkinleşecek "Okul hesabıyla giriş" seçeneği |
| Danışman paneli | Danışman | Öğrenci sayısı, dikkat gerektiren öğrenciler, bekleyen randevu talepleri, yaklaşan randevular |
| Öğrenci listesi | Danışman | Arama, sınıf/durum/GANO filtreleri; OBİS'ten gelen sütunlar ile danışmanlık sütunlarının ayrı gösterildiği tablo |
| Öğrenci detay | Danışman | Üstte OBİS bilgileri (kimlik, GANO, dönem ortalamaları, dersler, devamsızlık); altta görüşme notları, randevular, belgeler ve uyarılar |
| Randevu talebi | Öğrenci | Danışmanın haftalık müsait saatleri, görüşme türü ve konusu, taleplerin durumu |
| Belge yükleme | Öğrenci | Belge türü seçimi, dosya yükleme, yüklenen belgelerin durumu |

Tasarımlarda OBİS'ten gelen veriler gri zeminli ve "OBS" etiketli alanlarda gösterilmiştir; bu sayede hangi verinin Bilgi İşlem izni gerektirdiği arayüz üzerinde de görülebilmektedir.

Geliştirme sürecinde eklenecek ekranlar: görüşme notu formu, danışmanın randevu yönetimi, eksik dersler görünümü, öğrenci ana paneli, danışman atama, kullanıcı yönetimi, müfredat ve uyarı eşiği ayarları.

**Mobil uygulama ekranları:** giriş, ana sayfa (öğrenci: danışman bilgisi, yaklaşan randevu, akademik özet; danışman: dikkat gerektiren öğrenciler ve bekleyen talepler), randevu alma/yönetme, belge yükleme, bildirimler ve öğrenci detay (danışman için). Yönetim ekranları mobil uygulamada yer almayacaktır.

## 13. Test Planı

- **Birim testleri:** İş kurallarının (atama, yetki kontrolü, uyarı kuralları, eksik ders hesabı, randevu çakışması) test edilmesi.
- **Yetki testleri:** Her rolün yalnızca izinli verilere eriştiğinin doğrulanması (örneğin bir danışmanın başka danışmanın öğrencisini görememesi).
- **Mobil testler:** Uygulamanın farklı ekran boyutlarında, Android ve iOS cihazlarda denenmesi.
- **Kullanıcı kabul testleri:** Raporda tanımlanan senaryoların uçtan uca denenmesi.

## 14. Geliştirme Sırası

Geliştirme aşağıdaki sırayla ilerleyecektir:

1. Proje iskeleti, veritabanı, giriş ve rol/yetki altyapısı, örnek veri; öğrenci listesi ve öğrenci detay ekranları
2. Görüşme notları, danışman atama, uyarı kuralları, eksik ders takibi ve danışman paneli
3. Randevu sistemi, belge yükleme, sistem içi bildirimler; mobil uygulama ekranları
4. Testler ve hata düzeltmeleri, Bilgi İşlem veri kaynağının bağlanması (erişim alındıysa), dokümantasyon ve sunum

Bilgi İşlem ile görüşme ve erişim talebi, geliştirmeyle paralel olarak en başta başlatılacaktır. Erişim proje süresi içinde sağlanamazsa sistem örnek veriyle teslim edilecek; gerçek veriye geçiş yalnızca veri çeken bileşenin değiştirilmesini gerektirecektir.

## 15. Bilgi İşlem'den Talep Listesi

- [ ] Öğrenci, danışman, ders kaydı, not ortalaması, devamsızlık ve danışman-öğrenci eşleşme verilerine salt okunur erişim
- [ ] Web servis dokümantasyonu veya veri şeması
- [ ] Servis yetkilendirme yöntemi bilgisi (API anahtarı/token/kullanıcı)
- [ ] Uygulama sunucusu IP adresinin izinli listeye eklenmesi veya VPN tanımı
- [ ] Merkezi giriş altyapısı varsa bağlantı bilgisi
- [ ] Uygulama sunucusunun mobil erişim için internete (yalnızca HTTPS) açılması izni
- [ ] Anonimleştirilmiş test verisi
- [ ] Barındırma ortamı, alan adı ve SSL sertifikası desteği
- [ ] Kişisel verilerin işlenmesine ilişkin gerekli izin ve protokol belgeleri

## 16. Sonuç

Öğrenci Danışmanlık Otomasyonu; danışmanların öğrenci bilgilerini kolayca takip edebilmesini, görüşme süreçlerini düzenli biçimde yürütebilmesini, riskli öğrencileri erken fark edebilmesini ve öğrencilerin danışmanlarına web ve mobil üzerinden kolayca ulaşabilmesini hedefleyen bir sistemdir.

Ön araştırma, üniversitenin öğrenci bilgi sisteminin ASP.NET tabanlı olduğuna dair güçlü işaretler ortaya koymuştur; bu nedenle sunucu tarafında ASP.NET Core + MSSQL tercih edilmiştir. Sistemin resmi verileri yalnızca okuması, Bilgi İşlem sistemlerine tek ve bilinen bir sunucu üzerinden bağlanması ve veri çeken kısmın ayrı bir bileşen olarak yazılması sayesinde proje, Bilgi İşlem erişimini beklemeden geliştirilebilecek ve erişim açıldığında gerçek veriye kolayca bağlanabilecektir.

Bilgi İşlem ile yapılacak görüşme sonrasında entegrasyon yöntemi ve altyapı ayrıntıları netleştirilecek; rapor bu doğrultuda güncellenecektir.

## Ek: Kaynaklar

- Selçuk Üniversitesi OBİS Öğrenci Bilgi Sistemi giriş sayfası: https://obis3.selcuk.edu.tr/
- Selçuk Üniversitesi Bilgi İşlem Daire Başkanlığı Birim İç Değerlendirme Raporu (2023): https://selcuk.edu.tr/contents/bilgi_islem/icerik/54897/B%C4%B0LG%C4%B0%20%20%C4%B0%C5%9ELEM%20DA%C4%B0RE%20BA%C5%9EKANLIGI%20B%C4%B0DR%202023_638448119908720086.pdf
