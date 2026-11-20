import { apiFetch } from './client'
import type { AlertSettings, AlertSettingsRequest, AlertSettingsUpdateResult, StudentAlerts } from './types'

/** Uyarılar (yalnızca danışman) ve bölüm uyarı eşikleri (yalnızca bölüm yetkilisi). Yetki kontrolü sunucudadır. */
export const alertsApi = {
  forStudent: (studentId: number) => apiFetch<StudentAlerts>(`/api/students/${studentId}/alerts`),
  settings: () => apiFetch<AlertSettings>('/api/settings/alerts'),
  updateSettings: (request: AlertSettingsRequest) =>
    apiFetch<AlertSettingsUpdateResult>('/api/settings/alerts', { method: 'PUT', body: JSON.stringify(request) }),
}
