import { apiDownloadToCache, apiFetch, apiUpload } from './client'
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
  /** Fotoğraf (5.6): seçildiği/çekildiği anda yüklenir, eskisinin yerine geçer. Dosya React Native biçiminde eklenir. */
  uploadPhoto: (photo: { uri: string; mimeType: string }) => {
    const form = new FormData()
    const name = photo.mimeType === 'image/png' ? 'foto.png' : 'foto.jpg'
    form.append('File', { uri: photo.uri, name, type: photo.mimeType } as unknown as Blob)
    return apiUpload<PhotoInfo>('/api/student/photo', form, { method: 'PUT' })
  },
  removePhoto: () => apiFetch<void>('/api/student/photo', { method: 'DELETE' }),
  /**
   * Fotoğrafı yetkili istekle uygulamanın önbelleğine indirir ve dosya adresini döner (herkese açık adres yok).
   * Ad yüklenme zamanını içerir: fotoğraf değişince eski önbellek dosyası kullanılmaz.
   */
  downloadPhoto: (path: string, uploadedAt: string) =>
    apiDownloadToCache(path, `foto-${path.replace(/\D/g, '') || 'ben'}-${Date.parse(uploadedAt)}.jpg`),
  provinces: () => apiFetch<ProvinceItem[]>('/api/reference/provinces'),
}
