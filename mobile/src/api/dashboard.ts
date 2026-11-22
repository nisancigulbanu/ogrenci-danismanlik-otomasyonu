import { apiFetch } from './client'
import type { StudentDashboard } from './types'

/** Öğrenci ana sayfası: tek istek (K-72). Danışman paneli 3.5.3'te eklenir. Yetki kontrolü sunucudadır. */
export const dashboardApi = {
  student: () => apiFetch<StudentDashboard>('/api/student/dashboard'),
}
