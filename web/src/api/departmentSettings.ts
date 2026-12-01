import { apiFetch } from './client'
import type { DepartmentSettings, DepartmentSettingsRequest, DepartmentSettingsUpdateResult } from './types'

/** Bölüm ayarları: GANO uyarı eşiği ve mezuniyet AKTS'si (yalnızca bölüm yetkilisi; yetki kontrolü sunucudadır). */
export const departmentSettingsApi = {
  get: () => apiFetch<DepartmentSettings>('/api/settings/department'),
  update: (request: DepartmentSettingsRequest) =>
    apiFetch<DepartmentSettingsUpdateResult>('/api/settings/department', { method: 'PUT', body: JSON.stringify(request) }),
}
