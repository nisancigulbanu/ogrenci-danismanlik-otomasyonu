import { apiFetch } from './client'

/** Seçilebilir OBİS kaynağı (yalnızca geliştirme, 7.2). */
export interface ObisSourceOption {
  key: string
  label: string
  baseUrl: string
}

/** Seçili kaynak ve o kaynağın veritabanının durumu. ready: veri yüklü, giriş yapılabilir. */
export interface ObisSourceInfo {
  current: string
  options: ObisSourceOption[]
  ready: boolean
  students: number
  message: string | null
}

/**
 * Giriş ekranındaki OBİS kaynağı seçicisi: sahte OBİS servisi (ObisMock) ya da okulun test servisi.
 * Uç yalnızca geliştirme ortamında ve Obis:SourceSwitch:Enabled açıkken vardır; yoksa 404 döner (seçici gösterilmez).
 */
export const devObisSourceApi = {
  get: () => apiFetch<ObisSourceInfo>('/api/dev/obis-source', {}, false),
  /** Kaynağı değiştirir; o kaynağın veritabanı boşsa senkronizasyon çalışır (okul servisinde birkaç saniye sürer). */
  select: (source: string) =>
    apiFetch<ObisSourceInfo>('/api/dev/obis-source', { method: 'PUT', body: JSON.stringify({ source }) }, false),
}
