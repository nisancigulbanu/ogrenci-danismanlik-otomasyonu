# 1. Önyüz: Web ve mobil

## Bir cümlede
İki istemci var: **web** (Vite + React 19 + TypeScript) ve **mobil** (Expo / React Native + expo-router). İkisi de aynı API'yi kullanır; iş kuralı içermezler, yalnızca veriyi gösterir ve istek gönderirler.

## Anlatılacaklar
1. **Kim neyi nerede kullanır**
   - Web: dört rolün hepsi. Yönetim ekranları (bölüm ayarları, danışman atamaları, senkronizasyon) **yalnızca web'de**.
   - Mobil: öğrenci ve danışmanın günlük işleri (randevu, belge, bildirim, öğrenci detayı, not). Yönetici mobilde girerse "web gerekli" ekranı görür (`mobile/src/app/web-gerekli.tsx`).
2. **Ekranlar (rol bazında)** — kök `README.md` "Neler yapılabiliyor" tablosu.
   - Danışman: Panel, Öğrencilerim (filtre + Excel), öğrenci detayı (OBS alanı, uyarılar, notlar, bilgi formu, burs puanı), Randevular, Müsaitlik, Belgeler, Arşiv.
   - Öğrenci: Ana sayfa, Randevu talebi, Belgelerim, Bilgi formum (fotoğraf/kameradan çek), Bildirimler, danışmana mail.
   - Bölüm başkanı: aynı ekranlar salt okunur + Bölüm ayarları + Danışman atamaları (salt okunur).
   - Sistem yöneticisi: Senkronizasyon ekranı.
3. **Tasarım kuralları**
   - OBİS verisi **gri zemin + kilit ikonlu "OBS" etiketi** (`web/src/components/ObsPanel.tsx`); danışmanlık verisi beyaz kart.
   - Turuncu = risk, yeşil = olumlu; kırmızı yok; renk tek başına anlam taşımaz (rozet metni de var).
   - Renk/font koda gömülmez: web'de CSS değişkenleri (`web/src/styles/`), mobilde `mobile/src/theme.ts`. Font IBM Plex Sans.
   - Tarih biçimi `14 Eki 2026` (`web/src/lib/format.ts`).
   - Referans tasarımlar: `Danışmanlık Otomasyonu Ekranları-png/`.
4. **Klasör yapısı (web)**
   - `src/pages/` ekranlar, `src/components/` ortak bileşenler (Button, Card, Badge, Dialog, Pagination, FileDropZone…), `src/api/` API çağrıları, `src/auth/` oturum ve rol korumaları (`RequireAuth`, `RequireRole`), `src/lib/` yardımcılar.
   - Mobilde dosya tabanlı yönlendirme: `mobile/src/app/ogrenci/…`, `mobile/src/app/danisman/…`.
5. **API ile konuşma**
   - Tipler backend'in OpenAPI tanımından **otomatik üretilir** (`npm run api:types` → `src/api/schema.d.ts`); backend değişince TS derlemesi uyumsuzluğu yakalar.
   - Veri çekme/önbellek: TanStack Query (`@tanstack/react-query`).
   - `src/api/client.ts`: access token'ı ekler, 401 gelirse token'ı yenileyip isteği tekrarlar.
   - Web: access token yalnızca bellekte, refresh token httpOnly cookie'de (JS okuyamaz). Mobil: token gövdede. (Ayrıntısı Arka yüz A'da.)
6. **Güvenlik notu (tek cümle):** Arayüz yetkisiz düğmeleri gizler ama **güvenlik sunucudadır**; adres çubuğuna başka öğrencinin numarası yazılırsa sunucu reddeder (demoda gösterilir).
7. **Test ve kalite:** Web'de Vitest + Testing Library, mobilde Jest; `oxlint` + TypeScript strict.

## Gösterilebilecek kod
- `web/src/components/ObsPanel.tsx` (OBS alanı), `web/src/auth/RequireRole.tsx` (rol koruması), `web/src/api/client.ts` (token yenileme), `mobile/src/theme.ts`.

## Olası sorular
| Soru | Kısa cevap |
| --- | --- |
| Neden React + React Native? | Aynı dil ve mantık; tek ekip iki istemciyi yazabiliyor. Expo ile tek koddan Android ve iOS. |
| Neden yönetim ekranları mobilde yok? | Ayarlar ve atamalar masa başı iş; mobil günlük işlere odaklı (tasarım ilkesi 6). |
| Arayüz yetkiyi gizliyorsa güvenli mi? | Gizlemek yalnızca kullanım kolaylığı; her istek sunucuda yeniden denetlenir. |
| Backend değişince önyüz nasıl haberdar oluyor? | OpenAPI'den tip üretiliyor; alan adı değişirse derleme hata verir. |
