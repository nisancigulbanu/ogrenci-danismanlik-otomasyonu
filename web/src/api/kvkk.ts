import { apiDownload, apiFetch } from './client'
import type { MyConsent } from './types'

/** "KVKK ve gizlilik" sayfası: kendi rıza durumum, onam formu PDF'i, rızanın geri alınması (9.3). */
export const kvkkApi = {
  getMine: () => apiFetch<MyConsent>('/api/kvkk/me'),

  downloadPdf: () => apiDownload('/api/kvkk/me/pdf'),

  /** Öğrenci: bilgi formu, burs bilgileri ve fotoğraf silinir; sunucu tüm oturumları kapatır. */
  withdraw: () => apiFetch<void>('/api/kvkk/me/withdraw', { method: 'POST', body: JSON.stringify({ confirm: true }) }),
}
