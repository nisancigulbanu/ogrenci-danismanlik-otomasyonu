import { apiFetch } from './client'
import type { InfoFormRequest, InfoFormResponse, ProvinceItem } from './types'

export const infoFormsApi = {
  /** Giriş yapmış öğrencinin formu (henüz doldurulmadıysa fields boş). */
  getMine: () => apiFetch<InfoFormResponse>('/api/student/info-form'),
  saveMine: (request: InfoFormRequest) =>
    apiFetch<InfoFormResponse>('/api/student/info-form', { method: 'PUT', body: JSON.stringify(request) }),
  /** Danışman ve bölüm başkanı için salt okunur. */
  getForStudent: (studentId: number) => apiFetch<InfoFormResponse>(`/api/students/${studentId}/info-form`),
  provinces: () => apiFetch<ProvinceItem[]>('/api/reference/provinces'),
}
