# Kabul testi (Senaryo 1–7)

Rapor Bölüm 7'deki kullanıcı senaryolarını, çalışan API'ye karşı gerçek demo hesaplarıyla baştan sona yürüten betik. Her senaryoda yetki sınırları da denenir (ör. başka danışmanın öğrencisi 403, danışman OBİS bağlantı ayarını göremez). Sonuçların ekran görüntülü kaydı: [`docs/senaryolar.md`](../../docs/senaryolar.md).

> **Uyarı:** Betik veriyi değiştirir (görüşme notu, randevu, belge, uyarı eşiği). Yalnızca **yeni kurulmuş yedek veritabanında** çalıştırın. İkinci kez çalıştırmadan önce veritabanını sıfırlayın.

Betik API'nin `yedek` profiline (uygulama içi sahte veri) göre yazılmıştır; okulun test servisine istek göndermez.

## Gereksinim

Python 3.10+ (yalnızca standart kütüphane; ek paket yok).

## Çalıştırma

```bash
# 1. API'yi yedek profiliyle başlatın (ilk açılışta OgrenciDanismanlik_Yedek veritabanını ve örnek kayıtları kurar)
cd backend
dotnet run --project src/OgrenciDanismanlik.Api --launch-profile yedek

# 2. Ayrı bir terminalde, depo kökünden
python tools/kabul-testi/senaryolar.py                 # varsayılan: http://localhost:5249
python tools/kabul-testi/senaryolar.py --head furkan.sari2@selcuk.edu.tr   # bölüm başkanının e-postası (varsayılan)
```

Sıfırlamak için API'yi kapatıp `OgrenciDanismanlik_Yedek` veritabanını silin (ör. `Database__Name=OgrenciDanismanlik_Yedek` ortam değişkeniyle `dotnet ef database drop`).

Giriş kurumsal e-postayla yapılır; şifre herkes için `Yedek2026!` (yalnızca bu profilde). Bölüm yetkilisi adımlarında betik bölüm başkanı olarak girip "bölüm başkanı" görünümüne geçer.

Çıktı her kontrolü `OK` / `HATA` olarak yazar; sonunda toplam verilir. Tüm kontroller geçerse çıkış kodu 0'dır.

## Kapsam dışı

Audit kayıtları veritabanına doğrudan bakmayı gerektirdiği için burada denetlenmez; xUnit entegrasyon testleri (`backend/tests`) kapsar. Gece görevinin kendiliğinden çalışması da burada değil, `docs/planlar/4.2-gece-senkronizasyonu.md`'deki uçtan uca denemede gösterildi.
