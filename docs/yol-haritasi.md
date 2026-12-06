# Genel Yol Haritası – Öğrenci Danışmanlık Otomasyonu

Projenin genel planı: aşamalar (0–4) ve alt adımlar (1.1, 1.2 …). Her alt adıma geçerken ayrıntılı bir plan yazılıp onaya sunulur; dosyalar, paketler ve migration'lar o aşamada netleşir.

- **Ayrıntılı adım planları:** [`planlar/`](planlar/)
- **Alınan kararlar ve nedenleri:** [`kararlar.md`](kararlar.md)
- **Kaynaklar:** rapor Bölüm 6 (F1–F14), 7 (senaryolar), 11 (DB taslağı), 14 (geliştirme sırası); `CLAUDE.md`; tasarımlar `Danışmanlık Otomasyonu Ekranları-png/`.

## Çalışma şekli (her adımda)
1. Adımın ayrıntılı planı → onay (paket, şema, migration ve mimari değişiklikleri burada açıkça listelenir).
2. Uygulama + test (build, birim/yetki testleri, gerekiyorsa uygulamayı çalıştırma).
3. Türkçe özet + önerilen commit mesajı (commit'i kullanıcı yapar).
4. Karar kaydına (`kararlar.md`) o adımda alınan kararlar eklenir, bu dosyadaki "Durum" güncellenir.
5. Gerekirse CLAUDE.md'deki "Komutlar" bölümü güncellenir (kısa tutulur).

## Aşama 0 – Hazırlık
- 0.1 Ortam kontrolü: .NET 10 SDK (ilk planda .NET 8'di, bkz. K-1), Node LTS, Docker Desktop, `dotnet-ef` aracı. Eksik olan varsa kurulumu kullanıcı yapar.
- 0.2 `git init` (kullanıcı) + kök `.gitignore` + `README.md` iskeleti.
- 0.3 `docker-compose.yml`: SQL Server konteyneri.

## Aşama 1 – İskelet, giriş, öğrenci listesi/detay (rapor 14.1)
- 1.1 **Backend iskeleti:** solution + Api/Application/Domain/Infrastructure + tests projeleri, katman referansları, health endpoint.
- 1.2 **Domain + DB (ilk migration):** OBİS kaynaklı tablolar (Students, Advisors, Courses, Terms, StudentCourseEnrollments, devamsızlık), AdvisorAssignments, AuditLogs. Diğer tablolar ilgili aşamada eklenir.
- 1.3 **OBİS soyutlaması + sahte veri:** `IObisDataSource`, Bogus ile sahte implementasyon, senkronizasyonla yerel DB'ye seed.
- 1.4 **Kimlik doğrulama:** Identity + JWT access/refresh, 4 rol, seed kullanıcılar, giriş endpoint'i, **yöneticinin şifre sıfırlaması** (e-postayla sıfırlama Zimbra erişimine kalır), **KVKK aydınlatma metni** (ilk girişte gösterilir, onay tarihi kaydedilir).
- 1.5 **Yetki + audit:** "danışman yalnızca aktif atanmış öğrencisini görür" policy'si, audit log middleware/servisi, yetki testleri.
- 1.6 **Öğrenci API'leri:** liste (arama, filtre, sayfalama) ve detay (OBS bilgileri, dönem ortalamaları, dersler, devamsızlık).
- 1.7 **Web iskeleti:** Vite + React + TS, tasarım tokenları, uygulama kabuğu (sol menü, üst bar), router, API istemcisi, auth akışı.
- 1.8 **Web ekranları:** Giriş, Öğrenci listesi, Öğrenci detay (yalnızca OBS kısmı; danışmanlık kayıtları alanı boş durumla).

## Aşama 2 – Danışmanlık çekirdeği (rapor 14.2)
- 2.1 Görüşme notları (CRUD, öğrenciyle paylaşma, takip işareti) + detay ekranındaki zaman çizelgesi
- 2.2 Danışman atama (tekli/toplu, geçmiş, tek aktif atama kuralı) + yönetici ekranı
- 2.3 Uyarı kuralları (GANO, devamsızlık, ders tekrarı; eşikler yönetici ayarından) + elle takip işareti
- 2.4 Müfredat girişi + eksik ders hesabı
- 2.5 Danışman paneli (KPI'lar, dikkat gerektiren öğrenciler)

## Aşama 3 – Randevu, belge, bildirim, mobil (rapor 14.3)
- 3.1 Müsaitlik dilimleri + randevu talebi/onay/öneri (çakışma kuralı) + **öğrencinin iptali, danışmanın "tamamlandı/gelmedi" işaretlemesi**
- 3.2 Belge yükleme (tür/boyut kontrolü, diskte saklama) + inceleme durumu
- 3.3 Sistem içi bildirimler (**"danışmanınız değişti"** bildirimi dahil)
- 3.4 Öğrenci ana sayfası (web)
- 3.5 Mobil (Expo + TS): giriş, ana sayfa, randevu, belge, bildirimler, öğrenci detay (danışman). Üç alt adım: 3.5.1 iskelet ve giriş, 3.5.2 öğrenci ekranları, 3.5.3 danışman ekranları

## Aşama 4 – Tamamlama (rapor 14.4)
- 4.1 Eksik testler, senaryoların uçtan uca denenmesi (rapor Bölüm 7)
- 4.2 Gece senkronizasyon job'ı + hata bildirimi; erişim alındıysa gerçek OBİS implementasyonu
- 4.3 Dokümantasyon (README, kurulum) ve sunum hazırlığı

## Aşama 5 – Hoca gereksinimleri
Kaynak: hocanın gereksinim listesi (proje dışı belge, `Claude-Prompt-Hoca-Gereksinimleri.md`). Önce mevcut durumla karşılaştırılıp eksik listesi çıkarıldı, sıra kullanıcıyla belirlendi. Her adımda tek gereksinim; açık sorular tahminle değil kullanıcıya sorularak çözülür.
- 5.1 Sahte OBİS servisi (ayrı mock API) ve HTTP veri kaynağı; 6 haneli bölüm kodu, Selçuk e-postaları, genişletilmiş öğrenci durumları, bölüm başkanı
- 5.2 OBİS ile giriş (şifre saklanmaz, e-posta ile giriş, rol yerel veriden)
- 5.3 Duruma göre listeleme, bölüm başkanının danışmanla aynı yetkisi, notlarda yazarın unvanı ve adı
- 5.4 Öğrenci bilgi formu ve forma özel KVKK onayı
- 5.5 Burslar kurum kurum
- 5.6 Fotoğraf (dosya/kamera, korumalı sunum)
- 5.7 Burs puanlaması ve ayarlar ekranı
- 5.8 Filtreler ve Excel'e aktarma
- 5.9 Kapsam dışı temizliği (ders, not, müfredat ekranları ve uyarıları)

## Aşama 6 – Fakülte belgeleri
- 6.1 Bilgi formu fakültenin basılı formuyla (TF-ÖİŞL-13) aynı; PDF çıktısı bu düzende, burs alanları ayrı bölümde
- 6.2 Danışman atamaları yalnızca OBİS'ten; bölüm başkanı atamaları salt okunur görür

## Aşama 8 – Hoca istekleri (6 Ara 2026 toplantısı)
Kaynak: son sunumdaki istek listesi. Mevcut durumla karşılaştırılıp sıra kullanıcıyla belirlendi; her adımda önce ayrıntılı plan ve onay.
- 8.1 Randevuda "Diğer" seçilince zorunlu konu başlığı; danışmanın görebildiği takip nedeni
- 8.2 Adım adım bilgi formu, taslak kayıt ve doluluk yüzdesi (zorunlu alan listesi onaylandı)
- 8.3 Dinamik filtre (alan / işlem / değer etiketleri)
- 8.4 Görüşmeleri Excel'e aktarma
- 8.5 Döneme göre müsaitlik (güz/bahar) ve bölüm başkanına çıktı
- 8.6 Belge kategorileri (tarih aralığı, "Diğer", filtre, dönem sonunda arşiv)
- 8.7 Mail gönderme (Zimbra / SMTP), şablonlar, özel ve okul maili

## Kapsam dışı / sonraya bırakılanlar
- **Mesajlaşma: askıda.** Menüde gösterilmez; istenirse en sonda eklenir.
- Kurumsal giriş (SSO): Bilgi İşlem bilgisi gelince eklenir. Giriş ekranında buton pasif kalır.
- Raporlar ekranı: tasarımda var, sonraya bırakılır. (Excel'e aktarma 5.8'de yapıldı.)

## Doğrulama (genel)
- Her alt adım sonunda `dotnet build` / `dotnet test`; web için `npm run build` / `npm test`.
- Aşama 1 sonunda uçtan uca kontrol: Docker'da DB ayağa kalkar, API çalışır, web'den danışman olarak giriş yapılır, yalnızca kendi öğrencileri listelenir, detay açılır, audit log kaydı oluşur; başka danışmanın öğrencisine erişim 403 döner.

## Durum
**Aşama 5:** 5.1 tamamlandı. Sahte OBİS servisi (`OgrenciDanismanlik.ObisMock`, 5250) ve `HttpObisDataSource`; bölüm kodu `331100` (ayarlarda tanımlı), Selçuk e-postaları, Erasmus / Farabi / Mevlana / yatay geçiş / disiplin uzaklaştırması durumları, "mezun olabilir", öğretim türü, disiplin cezası ve süre aşımı işaretleri, OBİS'ten bölüm başkanı; bölümden ayrılan öğrencinin ataması artık kapanıyor (K-110–K-115). 5.2 tamamlandı: kurumsal e-posta ve OBİS şifresiyle giriş; şifre OBİS'te doğrulanır, uygulamada saklanmaz (eski özetler silindi); hesap ilk girişte açılır; roller yerel veriden (bölüm başkanı OBİS'ten, sistem yöneticisi ayardan); bölüm başkanı danışman ve bölüm başkanı görünümleri arasında geçer; şifre değiştirme ve sıfırlama kalktı; kaydı silinmiş / yatay geçiş yapmış öğrenci giremez (K-116–K-120). 5.3 tamamlandı: öğrenciler OBİS öğrenim durumuna ve "mezun olabilir" işaretine göre listelenir (takip filtresinden ayrı); bölüm başkanı kendi bölümünde danışmanın gördüğü her şeyi salt okunur görür (detay, notlar, danışman geçmişi, uyarılar, randevular, belgeler); danışman başka danışmanın öğrencisini id ile açamaz (403); her not yazarın o anki unvanı ve adıyla kaydedilir (migration, mevcut notlar dolduruldu); detayda öğretim türü, disiplin ve süre aşımı; danışman geçmişi kartı (K-121–K-124). 5.4 tamamlandı: öğrenci bilgi formu web ve mobilde (kişisel, sağlık ve özel durumlar, anne-baba, aile ve ekonomik durum, gelir; TC yok); danışman ve bölüm başkanı salt okunur görür; KVKK metni 2.0'a bilgi formu ve açık rıza maddesi eklendi (herkes yeniden onaylar); form değerleri işlem kaydına yazılmaz; alan bazında hata mesajları (migration `AddStudentInfoForm`, K-125–K-128). 5.5 tamamlandı: burslar kurum kurum ayrı satırlar; KYK Bursu ve KYK Öğrenim Kredisi hazır gelir, aynı anda seçilemez (veritabanı da korur); diğer kurumları öğrenci ekler/siler, burs mu kredi mi seçer; satırlar formdan ayrı kaydedildiği için form kaydı satırları silmez; forma "burs veya kredi alıyor musunuz?" sorusu (migration `AddStudentScholarships`, K-129–K-130). 5.6 tamamlandı: öğrenci fotoğrafı dosyadan ya da kameradan (web'de tarayıcı kamerası, mobilde expo-image-picker), JPG/PNG ve en fazla 2 MB (içerikten denetlenir); hiçbir açık adresten sunulmaz, yalnızca öğrenci, aktif danışman ve bölüm başkanı görür; KVKK metni 2.1 (migration `AddStudentPhotos`, K-131–K-132). 5.7 tamamlandı: hocanın formuna göre 100 puanlık burs puanlaması (kişi başı gelir asgari ücrete oranlanır; aile, barınma, kardeş, gelir/burs, GANO), öncelikli gruplara ek puan (+20), ön eleme uyarıları, yemek bursu eşiği (60); 43 ayar bölüm başkanının ayarlar ekranından değişir, asgari ücret boş başlar; danışman ve bölüm başkanı detayda kategori dökümünü görür, öğrenci görmez (migration `AddScholarshipScoringSettings`, K-133–K-134). 5.8 tamamlandı: öğrenci listesinde birlikte kullanılabilen bilgi formu, burs ve puan filtreleri (şehit/gazi yakını, GANO en az, doğum yeri ve ailenin ili, resmi/gayriresmi engel, kan grubu, burs alan/almayan/KYK, burs puanı en az, yemek bursu ihtiyacı, danışman, form doldurmuş) web ve mobilde; filtrelenmiş liste Excel'e (.xlsx, ClosedXML) aynı satırlarla aktarılır, dışa aktarma kayda geçer; listeye burs puanı sütunu (K-135–K-136). 5.9 tamamlandı: hocanın kapsam dışı maddesine göre ders listesi, notlar, transkript, devamsızlık ve müfredat web, mobil ve API'den kalktı; uyarılar yalnızca düşük GANO; OBİS'ten yalnızca toplamlar (GANO, AKTS, bu dönem AKTS'si, dönem ortalamaları); mezuniyet AKTS'si ve GANO eşiği "Bölüm ayarları"nda (`DepartmentSettings`); ders tabloları veriyi taşıyan `RemoveCourseData` migration'ıyla silindi; ekleme ve kayıt ekranlarının olmadığı doğrulandı (K-137–K-141). Aşama 5 tamamlandı. **Aşama 6:** 6.1 tamamlandı: bilgi formu fakültenin "Öğrenci Bilgi Formu" (TF-ÖİŞL-13) ile aynı sıra ve satırlarda (TC kimlik no, uyruk, aile telefonu, anne/baba sosyal güvence ve iş yeri, ailede engelli birey, ailenin sahip oldukları, kent içi/dışı kardeş eklendi; formda ve puanlamada olmayan alanlar kaldırıldı); burs değerlendirme bilgileri ayrı bölümde; danışman, bölüm başkanı ve öğrenci formu fakülte düzeninde tek sayfa PDF olarak indirir (QuestPDF, indirme kayda geçer); KVKK metni 3.0 (migration `AlignInfoFormWithFacultyForm`, K-142–K-145). 6.2 tamamlandı: danışman ataması uygulamadan kaldırıldı (atama ucu, atama penceresi, "OBİS'ten farklı" filtresi); bölüm başkanı "Danışman atamaları" ekranında listeyi, danışmanların öğrenci sayılarını ve geçmişi salt okunur görür; senkronizasyonda her zaman OBİS kazanır, eski elle atamalar ilk senkronizasyonda OBİS'e döner; kabul testi Senaryo 5 yeniden yazıldı, 53 kontrol (migration yok, K-146).

**Aşama 8:** 8.1 tamamlandı: öğrenci randevu talebinde "Diğer"i seçerse zorunlu konu başlığı yazar, başlık her yerde "Diğer: <başlık>" olarak görünür; danışman takip işaretlerken neden yazmak zorunda, neden öğrenci detayında, zaman çizelgesinde ve panelde görünür, öğrenciye gösterilmez; web ve mobil (migration `AddTopicTitleAndFollowUpReason`, K-151–K-152). 8.2 tamamlandı: bilgi formu web ve mobilde altı adımlı; her adım taslak olarak kaydedilir, form yalnızca tüm zorunlu alanlar doluyken (%100) ve beyanla gönderilir, gönderilmiş form taslağa düşmez; zorunlu alanlar ve doluluk yüzdesi tek noktada (`InfoFormCompletion`, 29 koşulsuz alan + koşullular); danışman ve bölüm başkanı listede "Form" sütununu (Gönderildi / Taslak · %70 / Açılmadı) ve "Form durumu" filtresini, detayda doluluk ve eksik alanları görür, taslak salt okunur; burs puanı, PDF ve form filtreleri yalnızca gönderilmiş formdan; Excel'e form durumu ve doluluk (migration `AddInfoFormDrafts`, K-153–K-156). 8.3 tamamlandı: öğrenci listesinde hazır filtrelerin yanında özel filtre, web ve mobilde; danışman ve bölüm başkanı "Koşul ekle" ile alan → işlem → değer seçer (ör. "GANO > 3,30", "Yaş ≥ 25", "Burs puanı ≥ 60", "Doğum yeri: Konya, Ankara"), koşullar etiket olur, düzenlenir ve kaldırılır, hepsi birlikte (VE, en fazla 10) uygulanır ve Excel'e de gider; alanlar sunucudaki izinli listeden (57 alan: OBS, bilgi formu, sağlık evet/hayır ve oran, aile ve ekonomik durum, form ve burs, danışmanlık; T.C., iletişim ve açıklama metinleri yok); form koşulları yalnızca gönderilmiş formda, "cevaplanmamış" taslağı da görür; yaş doğum tarihinden (migration yok, K-157–K-160).

Tamamlanan: **Aşama 0, Aşama 1 (1.1–1.8), Aşama 2 (2.1–2.5), Aşama 3 (3.1–3.5.3), 4.1, 4.2 ve 4.3** — ilk yol haritası tamamlandı. Kararların ayrıntısı `kararlar.md`'de (K-1–K-109), adım planları `planlar/`'da. 3.1: randevu sistemi. Danışmanın haftalık müsaitliği, öğrencinin talebi (`/randevularim`), onay / ret / başka saat önerisi ve öğrencinin kabulü, iptal, "tamamlandı / gelmedi" (`/randevular`), çakışmanın veritabanı garantisi, danışman değişince açık randevuların iptali, panelde bekleyen talepler ve yaklaşan randevular. Ayrıca "bugün/şimdi" tek noktadan Europe/Istanbul'a göre hesaplanıyor (K-53). 3.2: belge yükleme. Öğrenci `/belgelerim`'de türü seçip PDF/JPG/PNG yükler (dosya imzası ve 10 MB denetimi, ilerleme çubuğu); danışman `/belgeler`'de ve öğrenci detayında görüntüler, "incelendi" ya da notlu "düzeltme istendi" der; öğrenci düzeltilmiş sürümü bağlı olarak gönderir. Dosyalar diskte GUID adla, indirme audit'li (K-58–K-64). 3.3: sistem içi bildirimler. Randevu, belge, danışman değişimi ve uyarılar için bildirimler (işlemle aynı kayıtta; serbest açıklamalar kopyalanmaz); uyarı ve atama bildirimleri danışmana gün içi özet; zil menüsü, `/bildirimler` ve menüde bekleyen sayı rozetleri; 60 saniyelik periyodik sorgu (K-65–K-71). 3.4: öğrenci ana sayfası (`/ana-sayfa`). Tek özet uç noktasından danışman kartı, OBS akademik özet (GANO nötr, yalnızca sınıra yakın devamsızlık vurgulu), yaklaşan randevu ve tek tıkla kabul edilebilen saat önerileri, belge durumu ve paylaşılan son notlar; öğrencinin not listesi ayrı uç nokta ve takip/uyarı alanı olmayan ayrı tiple, tam liste yalnızca danışmana; danışmanın öğrenci detayında randevular kartı (K-72–K-76). 3.5 üç alt adıma bölündü (K-77). 3.5.1: mobil iskelet (`mobile/`, Expo + expo-router). Giriş, hesap kurulumu (önce şifre, sonra KVKK), rol bazlı sekmeler (öğrenci ve danışman; yönetici rolleri "web gerekli" ekranına düşer); access token bellekte, refresh token SecureStore'da, yalnızca sunucu açıkça reddedince silinir; bağlantı yoksa "Tekrar dene" (K-78–K-84). 3.5.2: mobil öğrenci ekranları. Ana sayfa (tek istek; danışman, yaklaşan randevu ve kabul edilebilen öneriler, belge durumu, OBS akademik özet, paylaşılan notlar), Randevularım ve haftalık saat seçicili talep formu (kabul, açıklamalı iptal), Belgelerim (dosya seçiciden yükleme, ilerleme ve iptal, düzeltilmiş sürüm, geri çekme, indirip telefonda açma), bildirimler (mobil ekrana eşlenen bağlantılar, sekme rozeti, 60 sn ve ön plana dönüşte yenileme); ekranlar odağa gelince yenilenir (K-85–K-91). 3.5.3: mobil danışman ekranları. Panel (göstergeler, bekleyen talepleri onaylama ve başka saat önerme, dikkat gerektiren öğrenciler, planlanan görüşmeler, incelenecek belgeler), öğrenci listesi (arama, durum ve sınıf filtresi), öğrenci detayı (OBS bilgileri ve eşik altı GANO, eksik dersler, uyarılar, randevular, belgeleri açma ve inceleme), görüşme notu ekleme, düzenleme ve silme (paketsiz tarih girişi, ele alınan uyarılar, paylaşım ve takip), randevu yönetimi (ret, açıklamalı iptal, tamamlandı/gelmedi ve hazır not formu), belgeler ekranı; başka sekmeye gidişte Stack'in kökü de eklenir (K-92–K-96). 4.1: eksik testler ve senaryoların uçtan uca denenmesi. Rapor Bölüm 7, Senaryo 1–6 boş bir deneme veritabanında API betiğiyle (57/57 kontrol), web'de (1440 ve 390 px) ve mobil emülatörde denendi; sonuçlar ve ekran görüntüleri [`senaryolar.md`](senaryolar.md)'de. Eksik iki yetki testi eklendi (başka danışmanın tüm randevu işlemleri, başka öğrencinin eksik ders ilerlemesi). Düzeltilenler: web'de öğrencinin kendi iptal açıklaması artık "Açıklamanız", demo bildirimleri gerçek demo kayıtlarından üretiliyor, bildirim listesi açılınca rozet de yenileniyor (K-97–K-101). 4.2: gece senkronizasyonu. Her gece 02:00'de (İstanbul) kendiliğinden çalışan görev; veri yazmadan önce doğrulanır (mesajlar kişi bilgisi içermez); hata olursa veri korunur ve sistem yöneticisine ortak bir bildirim gider (ardışık hatalar tek bildirimde sayılır, hata ayrıntısı bildirime girmez); sistem yöneticisinin `/senkronizasyon` ekranı (son başarılı güncelleme, sonraki çalışma, "Şimdi çalıştır", çalışma geçmişi); okunmuş bildirimler 90 gün sonra silinir. Bilgi İşlem erişimi olmadığı için kaynak hâlâ sahte veri (K-102–K-106). 4.3: dokümantasyon ve sunum. Kök README yeniden yazıldı (özellikler, ilkeler, mimari şeması, kurulum, testler, yapılandırma, sorun giderme); `docs/yayina-alma.md` (üretim ayarları, gerçek OBİS'e geçiş, kontrol listesi), `docs/sunum.md` (canlı demo akışı, olası sorular) ve 16 slaytlık sunum destesi; Senaryo 1–7 kabul betiği `tools/kabul-testi/` altında (56/56). Belge çalışmasında bir açık eksik görüldü: üretimde kullanıcı hesabı açma yolu yok (K-107–K-109). **Açık kalanlar** ("Sonraki adımlar" tablosu): canlıdan önce kullanıcı hesapları ve Bilgi İşlem'den beklenenler (OBİS erişimi, sunucu/SSL, SSO); sonraki sürümde mesajlaşma, e-posta, raporlar.
