import { apiFetch } from './client'
import type { AdvisorDashboard, StudentDashboard } from './types'

/** Danışman paneli ve öğrenci ana sayfası (her biri yalnızca kendi rolü için; yetki kontrolü sunucudadır). */
export const dashboardApi = {
  advisor: () => apiFetch<AdvisorDashboard>('/api/advisor/dashboard'),
  student: () => apiFetch<StudentDashboard>('/api/student/dashboard'),
}
