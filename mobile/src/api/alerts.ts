import { apiFetch } from './client'
import type { StudentAlerts } from './types'

/** Öğrencinin uyarıları (danışman; bölüm başkanı salt okunur). Yetki kontrolü sunucudadır. */
export const alertsApi = {
  forStudent: (studentId: number) => apiFetch<StudentAlerts>(`/api/students/${studentId}/alerts`),
}
