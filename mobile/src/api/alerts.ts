import { apiFetch } from './client'
import type { CurriculumProgress, StudentAlerts } from './types'

/** Öğrencinin uyarıları ve eksik dersleri (yalnızca danışman; yetki kontrolü sunucudadır). */
export const alertsApi = {
  forStudent: (studentId: number) => apiFetch<StudentAlerts>(`/api/students/${studentId}/alerts`),
}

export const curriculumApi = {
  progress: (studentId: number) => apiFetch<CurriculumProgress>(`/api/students/${studentId}/curriculum-progress`),
}
