import { apiFetch } from './client'
import type {
  AdvisorPage,
  AssignAdvisorRequest,
  AssignAdvisorResult,
  AssignmentHistory,
  AssignmentState,
  AssignmentStudentList,
} from './types'

export interface AssignmentStudentParams {
  search?: string
  classYear?: number
  advisorId?: number
  state?: AssignmentState
  includeInactive?: boolean
  page?: number
  pageSize?: number
}

function toQuery(params: object): string {
  const query = new URLSearchParams()
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined && value !== '' && value !== false) {
      query.set(key, String(value))
    }
  }
  const text = query.toString()
  return text ? `?${text}` : ''
}

/** Danışman atama (yalnızca bölüm yetkilisi; yetki kontrolü sunucudadır). */
export const advisorAssignmentsApi = {
  students: (params: AssignmentStudentParams) =>
    apiFetch<AssignmentStudentList>(`/api/advisor-assignments/students${toQuery(params)}`),
  assign: (request: AssignAdvisorRequest) =>
    apiFetch<AssignAdvisorResult>('/api/advisor-assignments', { method: 'POST', body: JSON.stringify(request) }),
  history: (studentId: number) => apiFetch<AssignmentHistory>(`/api/students/${studentId}/advisor-assignments`),
  /** Bölümün danışmanları (pasifler dahil; atama penceresi yalnızca aktifleri gösterir). */
  advisors: () => apiFetch<AdvisorPage>('/api/advisors?includeInactive=true&pageSize=100'),
}
