/// <reference types="vitest/config" />
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// Geliştirmede /api istekleri backend'e yönlendirilir; web ve API aynı adresten (localhost:5173) çalışır,
// böylece CORS gerekmez ve SameSite=Strict refresh cookie'si çalışır.
// changeOrigin kapalı: tarayıcının gönderdiği Origin başlığı backend'deki CSRF kontrolüne aynen ulaşır.
const apiTarget = 'http://localhost:5249'

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    strictPort: true,
    proxy: {
      '/api': { target: apiTarget, changeOrigin: false },
      '/health': { target: apiTarget, changeOrigin: false },
    },
  },
  test: {
    environment: 'jsdom',
    globals: true,
    setupFiles: ['./src/test/setup.ts'],
    css: { modules: { classNameStrategy: 'non-scoped' } },
  },
})
