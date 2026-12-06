import * as Sharing from 'expo-sharing'
import { apiDownloadToCache, apiFetch, apiUpload } from './client'
import type { InfoFormDraftRequest, InfoFormRequest, InfoFormResponse, PhotoInfo, ProvinceItem, ScholarshipItem, ScholarshipRequest } from './types'

export const infoFormsApi = {
  /** Giriş yapmış öğrencinin formu (henüz doldurulmadıysa fields boş). */
  getMine: () => apiFetch<InfoFormResponse>('/api/student/info-form'),
  /** Taslak kaydı (8.2): boş alan serbest, yalnızca biçim denetlenir. Gönderilmiş formda tüm zorunlu alanlar istenir. */
  saveDraft: (request: InfoFormDraftRequest) =>
    apiFetch<InfoFormResponse>('/api/student/info-form', { method: 'PUT', body: JSON.stringify(request) }),
  /** Formu gönderir (8.2): tüm zorunlu alanlar dolu ve beyan onaylı olmalı. */
  submit: (request: InfoFormRequest) =>
    apiFetch<InfoFormResponse>('/api/student/info-form/submit', { method: 'POST', body: JSON.stringify(request) }),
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

/**
 * Bilgi formunu fakülte formu (TF-ÖİŞL-13) düzeninde PDF olarak açar (6.1): önbelleğe indirir, sonra telefonun
 * "Birlikte aç / Paylaş" sayfasını gösterir. studentId verilmezse öğrencinin kendi formu. Danışman/bölüm başkanı
 * indirmesi sunucuda kayda geçer.
 */
export async function openInfoFormPdf(studentId?: number, studentNumber?: string): Promise<void> {
  const path = studentId === undefined ? '/api/student/info-form/pdf' : `/api/students/${studentId}/info-form/pdf`
  const fileName = `ogrenci-bilgi-formu${studentNumber ? `-${studentNumber}` : ''}-${Date.now()}.pdf`
  const uri = await apiDownloadToCache(path, fileName)
  if (!(await Sharing.isAvailableAsync())) {
    throw new Error('Bu cihazda dosya açılamıyor.')
  }
  await Sharing.shareAsync(uri, { mimeType: 'application/pdf', dialogTitle: 'Öğrenci bilgi formu' })
}
