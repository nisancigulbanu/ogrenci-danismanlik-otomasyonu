import { apiFetch } from './client'
import type { BloodType, InfoFormStatus, StudentDetail, StudentPage, StudentStatus } from './types'

export interface StudentListParams {
  search?: string
  classYear?: number
  page?: number
  pageSize?: number
  /** Yalnızca danışman: uyarısı/takip işareti olanlar veya olmayanlar */
  status?: 'attention' | 'normal'
  // OBİS ve 5.8 filtreleri (web'deki StudentListParams ile aynı adlar)
  obisStatus?: StudentStatus
  canGraduate?: boolean
  gpaMin?: number
  /** Formun durumu (8.2): gönderildi / taslak / açılmadı */
  formStatus?: InfoFormStatus
  martyrOrVeteranRelative?: boolean
  birthProvinceCode?: number
  familyProvinceCode?: number
  reportedDisability?: boolean
  unreportedHealthIssue?: boolean
  bloodType?: BloodType
  scholarship?: 'any' | 'none' | 'kyk'
  scoreMin?: number
  needsMealScholarship?: boolean
}

function toQuery(params: StudentListParams): string {
  const query = new URLSearchParams()
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined && value !== '') query.set(key, String(value))
  }
  const text = query.toString()
  return text ? `?${text}` : ''
}

/** Web'deki web/src/api/students.ts ile aynı uç noktalar (danışmanın kullandığı kısım). Yetki kontrolü sunucudadır. */
export const studentsApi = {
  list: (params: StudentListParams) => apiFetch<StudentPage>(`/api/students${toQuery(params)}`),
  detail: (id: number) => apiFetch<StudentDetail>(`/api/students/${id}`),
}
