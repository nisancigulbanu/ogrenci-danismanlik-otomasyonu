# Öğrenci Danışmanlık Otomasyonu

Akademik danışmanların öğrencilerini takip ettiği; görüşme, randevu ve belge süreçlerini yönettiği web ve mobil uygulama. Ayrıntılar için: [Proje raporu](Ogrenci_Danismanlik_Otomasyonu_Proje_Raporu.md).

## Klasörler

| Klasör | İçerik |
| --- | --- |
| `backend/` | ASP.NET Core 10 Web API (katmanlı mimari) |
| `web/` | React + TypeScript web arayüzü (Vite) |
| `mobile/` | Expo mobil uygulama *(henüz yok)* |
| `Danışmanlık Otomasyonu Ekranları-png/` | Arayüz tasarım referansları |

## Gereksinimler

- .NET 10 SDK
- Node.js 22+
- Docker Desktop
- `dotnet-ef` aracı: `dotnet tool install --global dotnet-ef`

## Kurulum

```bash
# 1. Veritabanı
cp .env.example .env          # şifreyi düzenleyin
docker compose up -d

# 2. Gizli ayarlar (repoya girmez)
cd backend
dotnet user-secrets set "ConnectionStrings:Default" "Server=localhost,1433;Database=OgrenciDanismanlik;User Id=sa;Password=<.env'deki şifre>;TrustServerCertificate=True" --project src/OgrenciDanismanlik.Api
dotnet user-secrets set "Jwt:SigningKey" "<en az 32 karakterlik rastgele bir metin>" --project src/OgrenciDanismanlik.Api

# 3. Veritabanı tabloları
dotnet ef database update --project src/OgrenciDanismanlik.Infrastructure --startup-project src/OgrenciDanismanlik.Api

# 4. Backend
dotnet build
dotnet test
dotnet run --project src/OgrenciDanismanlik.Api
```

İlk çalıştırmada boş veritabanı sahte OBİS verisiyle doldurulur ve demo hesaplar açılır. API'yi tarayıcıdan denemek için: http://localhost:5249/scalar

```bash
# 5. Web arayüzü (ayrı terminalde, backend çalışırken)
cd web
npm install
npm run dev        # http://localhost:5173
```

## Demo hesaplar (yalnızca geliştirme)

Tüm demo hesapların şifresi `Demo123!`. İlk girişte KVKK aydınlatma metninin onaylanması istenir.

| Kullanıcı adı | Rol |
| --- | --- |
| `ayse.kaya` | Danışman |
| `220201034` (Mehmet Yılmaz) | Öğrenci; diğer öğrenciler de öğrenci numarasıyla girer |
| `bolum.admin` | Bölüm yetkilisi |
| `sistem.admin` | Sistem yöneticisi |

> Geliştirmede yalnızca sahte (üretilmiş) öğrenci verisi kullanılır.
