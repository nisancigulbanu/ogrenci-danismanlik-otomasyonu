# 2. Arka yüz A: Mimari, kimlik doğrulama, yetki, KVKK

## Bir cümlede
Backend ASP.NET Core 10 (LTS) Web API; dört katmana ayrılmış. Kim olduğunu OBİS doğrular, ne görebileceğine sunucudaki tek bir yetki kuralı karar verir.

## Anlatılacaklar
1. **Katmanlı mimari** (`backend/src/`)
   - `Api`: controller'lar, JWT, middleware. → `Application`: iş kuralları, servisler, DTO, yetki. → `Domain`: entity + enum, **hiçbir şeye bağımlı değil**. `Infrastructure`: EF Core, OBİS bağlantısı, dosya depolama, gece görevi.
   - Bağımlılık yönü: Api → Application → Domain; Infrastructure → Application/Domain. Application veritabanını `IApplicationDbContext`, kullanıcıyı `ICurrentUser` arayüzüyle tanır → test edilebilir, değiştirilebilir.
   - Neden? Kurallar tek yerde (web ve mobil aynı kuralı kullanır), veri kaynağı değişince iş kuralı değişmez.
2. **Giriş (kimlik doğrulama)** — `Api/Controllers/AuthController.cs`, `Api/Auth/`
   - Kurumsal e-posta + şifre → şifreyi **OBİS doğrular** (`IObisAuthenticator`, yalnızca doğru/yanlış). Uygulama **şifre saklamaz** (eski şifre alanları `RemoveStoredPasswords` migration'ıyla kaldırıldı).
   - Hesap ilk girişte açılır; roller her girişte yerel veriden hesaplanır (bölüm başkanı = `Departments.HeadAdvisorId`).
   - Oturum: kısa ömürlü **JWT access token** (15 dk) + **refresh token** (veritabanında yalnızca hash'i). Web'de refresh token httpOnly + SameSite=Strict cookie'de, web isteklerinde Origin denetlenir; mobilde gövdede.
   - Token'da tek aktif rol; bölüm başkanı `switch-role` ile danışman görünümüne geçer.
   - Identity yalnızca hesap, rol ve kilitlenme (çok yanlış denemede kilit) için.
3. **Yetki: `IStudentAccessPolicy`** — `Application/Students/StudentAccessPolicy.cs` (**göstermek için en iyi dosya**)
   - Öğrenci: yalnızca kendisi. Danışman: yalnızca **aktif** atanmış öğrencileri. Bölüm başkanı: kendi bölümünün hepsi, **salt okunur**. Sistem yöneticisi: hiç öğrenci verisi yok.
   - Öğrenci verisi sunan **her** servis bu politikayı kullanır; sorgu en baştan filtrelenir (`VisibleStudents()`), detay için `CheckDetailAccessAsync`. Ret durumu işlem kaydına yazılır.
   - Endpoint'ler varsayılan olarak giriş ister; rol kısıtları controller'da.
4. **KVKK ve en az yetki**
   - Bilgi formu (TC, adres, sağlık, aile/gelir) yalnızca açık rızayla; ilk girişte KVKK onayı **sunucuda zorunlu** (`AccountSetupGate.cs`, `KvkkController`). Rıza kayıtları `ConsentRecords` tablosunda.
   - Formu yalnızca öğrenci, aktif danışmanı, bölüm başkanı görür. TC kimlik no Excel'e girmez.
   - **İşlem kaydı (audit):** giriş, öğrenci kaydı görüntüleme, kayıt değişikliği `AuditLogs`'a yazılır; form değerleri ve serbest metinler yazılmaz (maskelenir). Mekanizması Veritabanı B'de.
   - Dosyalar herkese açık adresten değil, yalnızca yetki denetimli uçlardan sunulur.
5. **Hata ve dokümantasyon:** Hatalar standart `ProblemDetails` JSON'u; API dokümanı OpenAPI + Scalar (`http://localhost:5249/scalar`).

## Gösterilebilecek kod
- `StudentAccessPolicy.cs` (kurallar yorum olarak yazılı), `Program.cs` (JWT ayarı), `Api/Auth/WebAuthCookies.cs`, `tests/…IntegrationTests/StudentAccessPolicyTests.cs`.

## Olası sorular
| Soru | Kısa cevap |
| --- | --- |
| Şifreyi neden saklamıyorsunuz? | Şifrenin sahibi OBİS; saklamamak sızıntı riskini sıfırlar. |
| Refresh token çalınırsa? | Veritabanında hash'i var, iptal edilebilir; web'de JS'nin erişemediği cookie'de. |
| Danışman başka öğrenciyi görebilir mi? | Hayır; sorgu sunucuda filtrelenir, her rol için entegrasyon testi var. |
| Neden 4 katman? | Kurallar tek yerde, test edilebilir; OBİS ya da veritabanı değişse iş kuralı değişmez. |
