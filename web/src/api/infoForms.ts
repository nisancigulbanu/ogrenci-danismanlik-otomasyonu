import { apiFetch } from './client'
import type { InfoFormRequest, InfoFormResponse, ProvinceItem, ScholarshipItem, ScholarshipRequest } from './types'

export const infoFormsApi = {
  /** Giriş yapmış öğrencinin formu (henüz doldurulmadıysa fields boş). */
  getMine: () => apiFetch<InfoFormResponse>('/api/student/info-form'),
  saveMine: (request: InfoFormRequest) =>
    apiFetch<InfoFormResponse>('/api/student/info-form', { method: 'PUT', body: JSON.stringify(request) }),
  /** Danışman ve bölüm başkanı için salt okunur. */
  getForStudent: (studentId: number) => apiFetch<InfoFormResponse>(`/api/students/${studentId}/info-form`),
  /** Burs satırları formdan bağımsız, hemen kaydedilir (5.5). */
  addScholarship: (request: ScholarshipRequest) =>
    apiFetch<ScholarshipItem>('/api/student/scholarships', { method: 'POST', body: JSON.stringify(request) }),
  removeScholarship: (id: number) => apiFetch<void>(`/api/student/scholarships/${id}`, { method: 'DELETE' }),
  provinces: () => apiFetch<ProvinceItem[]>('/api/reference/provinces'),
}
