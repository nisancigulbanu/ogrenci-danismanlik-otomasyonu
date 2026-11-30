# Kabul testi (Senaryo 1–7)

Rapor Bölüm 7'deki kullanıcı senaryolarını, çalışan API'ye karşı gerçek demo hesaplarıyla baştan sona yürüten betik. Her senaryoda yetki sınırları da denenir (ör. başka danışmanın öğrencisi 403, sistem yöneticisi öğrenci verisi görmez). Sonuçların ekran görüntülü kaydı: [`docs/senaryolar.md`](../../docs/senaryolar.md).

> **Uyarı:** Betik veriyi değiştirir (görüşme notu, randevu, belge, danışman ataması, uyarı eşiği). Yalnızca **yeni kurulmuş demo veritabanında** çalıştırın. İkinci kez çalıştırmadan önce veritabanını sıfırlayın.

## Gereksinim

Python 3.10+ (yalnızca standart kütüphane; ek paket yok).

## Çalıştırma

```bash
# 1. Boş bir demo veritabanı (geliştirme veritabanını silip yeniden kurar)
cd backend
dotnet ef database drop --force --project src/OgrenciDanismanlik.Infrastructure --startup-project src/OgrenciDanismanlik.Api
dotnet ef database update --project src/OgrenciDanismanlik.Infrastructure --startup-project src/OgrenciDanismanlik.Api

# 2. Sahte OBİS servisi (ayrı terminal) ve API (ilk açılışta OBİS verisi ve demo kayıtlar gelir)
dotnet run --project src/OgrenciDanismanlik.ObisMock
dotnet run --project src/OgrenciDanismanlik.Api

# 3. Ayrı bir terminalde, depo kökünden
python tools/kabul-testi/senaryolar.py                 # varsayılan: http://localhost:5249
python tools/kabul-testi/senaryolar.py --api http://localhost:5249
python tools/kabul-testi/senaryolar.py --head furkan.sari2@selcuk.edu.tr   # bölüm başkanının e-postası (varsayılan)
```

Giriş kurumsal e-postayla yapılır; şifreyi sahte OBİS servisi doğrular (`Demo123!`). Bölüm yetkilisi adımlarında betik bölüm başkanı olarak girip "bölüm başkanı" görünümüne geçer.

Çıktı her kontrolü `OK` / `HATA` olarak yazar; sonunda toplam verilir. Tüm kontroller geçerse çıkış kodu 0'dır.

## Kapsam dışı

Audit kayıtları veritabanına doğrudan bakmayı gerektirdiği için burada denetlenmez; xUnit entegrasyon testleri (`backend/tests`) kapsar. Gece görevinin kendiliğinden çalışması da burada değil, `docs/planlar/4.2-gece-senkronizasyonu.md`'deki uçtan uca denemede gösterildi.
