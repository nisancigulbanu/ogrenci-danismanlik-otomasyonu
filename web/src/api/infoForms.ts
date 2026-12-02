import { apiDownload, apiFetch } from './client'
import type { InfoFormRequest, InfoFormResponse, PhotoInfo, ProvinceItem, ScholarshipItem, ScholarshipRequest } from './types'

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
  /** Fotoğraf (5.6): seçildiği anda yüklenir; eskisinin yerine geçer. Okuma apiDownload ile (herkese açık adres yok). */
  uploadPhoto: (file: Blob) => {
    const body = new FormData()
    body.append('File', file, file instanceof File ? file.name : 'kamera.jpg')
    return apiFetch<PhotoInfo>('/api/student/photo', { method: 'PUT', body })
  },
  removePhoto: () => apiFetch<void>('/api/student/photo', { method: 'DELETE' }),
  provinces: () => apiFetch<ProvinceItem[]>('/api/reference/provinces'),
  /** Fakülte formu (TF-ÖİŞL-13) düzeninde PDF (6.1). Öğrencinin kendisi: */
  pdfMine: () => apiDownload('/api/student/info-form/pdf'),
  /** Aktif danışman ve bölüm başkanı; indirme sunucuda kayda geçer. */
  pdfForStudent: (studentId: number) => apiDownload(`/api/students/${studentId}/info-form/pdf`),
}
