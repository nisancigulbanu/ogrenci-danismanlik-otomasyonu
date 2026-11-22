# Web arayüzü

Vite + React + TypeScript. Kurulum ve projenin tamamı için kök [`README.md`](../README.md).

```bash
npm install
npm run dev          # http://localhost:5173 — /api istekleri Vite proxy ile http://localhost:5249'a gider
npm test             # Vitest + Testing Library
npm run lint         # oxlint
npm run build        # tsc (strict) + vite build → dist/
npm run api:types    # backend çalışırken: OpenAPI'den src/api/schema.d.ts (elle düzenlenmez)
```

- `src/api/`: API istemcisi ve tipler. Access token yalnızca bellekte, refresh token httpOnly cookie'de (`X-Auth-Client: web`).
- `src/pages/`: ekranlar (rol başına menü `src/layout/navigation.ts`).
- `src/lib/`: saf yardımcılar (biçimlendirme, etiketler). Bazıları mobilde kopyalanmıştır; dosya başındaki notlara bakın.
- Renk ve yazı tipi CSS değişkenlerindedir (`src/styles/tokens.css`), koda gömülmez. OBİS verisi gri zeminde, "OBS" etiketiyle gösterilir.
