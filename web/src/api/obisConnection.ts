import { apiFetch } from './client'
import type { ObisConnection, ObisConnectionRequest, ObisConnectionTestRequest, ObisConnectionTestResult } from './types'

/** OBİS bağlantı ayarları (9.2): bölüm başkanı ve sistem yöneticisi (yetki kontrolü sunucudadır). */
export const obisConnectionApi = {
  get: () => apiFetch<ObisConnection>('/api/settings/obis-connection'),
  update: (request: ObisConnectionRequest) =>
    apiFetch<ObisConnection>('/api/settings/obis-connection', { method: 'PUT', body: JSON.stringify(request) }),
  /** Kaydetmeden sınar: servisin "health" ucuna tek istek. */
  test: (request: ObisConnectionTestRequest) =>
    apiFetch<ObisConnectionTestResult>('/api/settings/obis-connection/test', { method: 'POST', body: JSON.stringify(request) }),
}
