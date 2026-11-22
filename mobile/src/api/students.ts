import { apiFetch } from './client'
import type { StudentDetail, StudentPage } from './types'

export interface StudentListParams {
  search?: string
  classYear?: number
  page?: number
  pageSize?: number
  /** Yalnızca danışman: uyarısı/takip işareti olanlar veya olmayanlar */
  status?: 'attention' | 'normal'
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
