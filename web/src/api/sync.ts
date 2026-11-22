import { apiFetch } from './client'
import type { SyncRunPage, SyncStatus } from './types'

/** Sistem yöneticisinin OBİS senkronizasyonu ekranı (4.2). */
export const syncApi = {
  status: () => apiFetch<SyncStatus>('/api/admin/sync'),
  runs: (page = 1, pageSize = 20) => apiFetch<SyncRunPage>(`/api/admin/sync/runs?page=${page}&pageSize=${pageSize}`),
  /** Arka planda başlatır (202); zaten çalışıyorsa 409. */
  run: () => apiFetch<SyncStatus>('/api/admin/sync/run', { method: 'POST' }),
}
