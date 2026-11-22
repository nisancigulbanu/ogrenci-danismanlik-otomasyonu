# Mobil uygulama

Expo (React Native) + TypeScript, expo-router. Öğrenci ve danışmanın günlük işleri içindir; yönetim ekranları yalnızca web'dedir (bölüm yetkilisi ve sistem yöneticisi girişte "web gerekli" ekranını görür). Kurulumun tamamı için kök [`README.md`](../README.md).

```bash
npm install
adb reverse tcp:8081 tcp:8081   # emülatörün Metro'ya ulaşması için
npx expo start --localhost      # emülatördeki Expo Go'da: exp://localhost:8081
npm test                        # Jest (src/test altında; src/app altına test konmaz)
npm run lint && npm run typecheck
npm run api:types               # backend çalışırken; web'deki openapi-typescript ile src/api/schema.d.ts
```

- API adresi `src/config.ts`: emülatörde `http://10.0.2.2:5249`, fiziksel cihazda `EXPO_PUBLIC_API_URL`.
- Access token bellekte, refresh token SecureStore'da; yalnızca sunucu açıkça reddedince silinir.
- `src/app/ogrenci/`, `src/app/danisman/`: rol bazlı sekmeler. Ortak bileşenler `src/components/kit.tsx`, renk ve yazı tipleri `src/theme.ts`.
- `src/lib/` altındaki bazı dosyalar web'deki karşılıklarının kopyasıdır; biri değişirse diğeri de güncellenir (dosya başındaki not).
