import { apiDownload, apiFetch } from './client'
import type {
  ArchiveCategoryResetResult,
  ArchiveSummary,
  ArchivedStudentDetail,
  ArchivedStudentPage,
  StudentStatus,
  TermSeason,
} from './types'

export const archiveApi = {
  summary: () => apiFetch<ArchiveSummary>('/api/archive/summary'),
  exportZip: (options?: { academicYear?: string; season?: TermSeason; includeFormerStudents?: boolean }) => {
    const params = new URLSearchParams()
    if (options?.academicYear && options?.season) {
      params.set('academicYear', options.academicYear)
      params.set('season', options.season)
    }
    if (options?.includeFormerStudents !== undefined) {
      params.set('includeFormerStudents', String(options.includeFormerStudents))
    }
    const query = params.toString()
    return apiDownload(`/api/archive/export${query ? `?${query}` : ''}`)
  },
  /** Arşivdeki öğrenciler (Salı revizyonu, madde 2): mezun / kaydı silinmiş, salt okunur. */
  students: (options: { search?: string; status?: StudentStatus; page?: number }) => {
    const params = new URLSearchParams()
    if (options.search) params.set('search', options.search)
    if (options.status) params.set('status', options.status)
    if (options.page && options.page > 1) params.set('page', String(options.page))
    const query = params.toString()
    return apiFetch<ArchivedStudentPage>(`/api/archive/students${query ? `?${query}` : ''}`)
  },
  student: (id: number) => apiFetch<ArchivedStudentDetail>(`/api/archive/students/${id}`),
  downloadDocument: (studentId: number, documentId: number) =>
    apiDownload(`/api/archive/students/${studentId}/documents/${documentId}/file`),
  archiveClosedCategories: () => apiFetch<ArchiveCategoryResetResult>('/api/archive/archive-closed-categories', { method: 'POST' }),
}
