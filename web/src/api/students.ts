import type { AdvancedFilterParams } from '../lib/studentFilters'
import { apiDownload, apiFetch } from './client'
import type { CurrentTerm, StudentDetail, StudentFilterCatalog, StudentPage, StudentStatus } from './types'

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
  /** Bilgi formu henüz gönderilmemiş (açılmadı veya taslak) öğrenciler */
  formIncomplete?: boolean
  /** Özel filtre koşulları (8.3): "alan:işlem:değer"; sorguda "c" olarak tekrarlanır, hepsi sağlanmalı */
  conditions?: string[]
}

/** Liste filtrelerini sorgu metnine çevirir (Excel'ler de aynı filtreleri kullanır). */
export function toQueryParams(params: StudentListParams): URLSearchParams {
  const query = new URLSearchParams()
  for (const [key, value] of Object.entries(params)) {
    if (key === 'conditions') {
      for (const condition of (value as string[] | undefined) ?? []) query.append('c', condition)
    } else if (value !== undefined && value !== '') {
      query.set(key, String(value))
    }
  }
  return query
}

function toQuery(params: StudentListParams): string {
  const text = toQueryParams(params).toString()
  return text ? `?${text}` : ''
}

export const studentsApi = {
  list: (params: StudentListParams) => apiFetch<StudentPage>(`/api/students${toQuery(params)}`),
  detail: (id: number) => apiFetch<StudentDetail>(`/api/students/${id}`),
  /** Özel filtrenin alan kataloğu (8.3): alanlar, işlemler, seçenekler ve sınırlar sunucudan. */
  filterFields: () => apiFetch<StudentFilterCatalog>('/api/students/filter-fields'),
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
