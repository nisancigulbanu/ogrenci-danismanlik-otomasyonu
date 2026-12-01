import type { AdvancedFilterParams } from '../lib/studentFilters'
import { apiDownload, apiFetch } from './client'
import type { CurrentTerm, StudentDetail, StudentPage, StudentStatus, Transcript } from './types'

/** Liste filtreleri; bilgi formu, burs ve puan filtreleri (5.8) AdvancedFilterParams'ta. */
export interface StudentListParams extends AdvancedFilterParams {
  search?: string
  classYear?: number
  gpaMin?: number
  gpaMax?: number
  page?: number
  pageSize?: number
  sort?: 'name' | 'number' | 'gpa' | 'classYear'
  /** Takip durumu (danışman ve bölüm yetkilisi): uyarısı/takip işareti olanlar veya olmayanlar */
  status?: 'attention' | 'normal'
  /** OBİS'teki öğrenim durumu (aktif, kayıt dondurmuş, Erasmus ...) */
  obisStatus?: StudentStatus
  /** OBİS "mezun olabilir" işareti; öğrenim durumundan bağımsızdır */
  canGraduate?: boolean
}

function toQuery(params: StudentListParams): string {
  const query = new URLSearchParams()
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined && value !== '') {
      query.set(key, String(value))
    }
  }
  const text = query.toString()
  return text ? `?${text}` : ''
}

export const studentsApi = {
  list: (params: StudentListParams) => apiFetch<StudentPage>(`/api/students${toQuery(params)}`),
  detail: (id: number) => apiFetch<StudentDetail>(`/api/students/${id}`),
  transcript: (id: number) => apiFetch<Transcript>(`/api/students/${id}/transcript`),
  /** Filtrelenmiş listenin Excel dosyası (5.8): listeyle aynı filtreler, sayfalama yok. */
  exportExcel: (params: StudentListParams) => {
    const { page: _page, pageSize: _pageSize, ...filters } = params
    return apiDownload(`/api/students/export${toQuery(filters)}`)
  },
}

export const termsApi = {
  /** Hiç dönem tanımlı değilse null (sunucu 204 döner). */
  current: async () => (await apiFetch<CurrentTerm | undefined>('/api/terms/current')) ?? null,
}
