import { apiFetch } from './client'
import type { StudentAlerts } from './types'

/** Uyarılar (danışman; bölüm yetkilisi salt okunur). GANO eşiği bölüm ayarlarındadır. Yetki kontrolü sunucudadır. */
export const alertsApi = {
  forStudent: (studentId: number) => apiFetch<StudentAlerts>(`/api/students/${studentId}/alerts`),
}
