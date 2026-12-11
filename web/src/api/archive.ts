import { apiDownload, apiFetch } from './client'
import type { ArchiveCategoryResetResult, ArchiveSummary, TermSeason } from './types'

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
  archiveClosedCategories: () => apiFetch<ArchiveCategoryResetResult>('/api/archive/archive-closed-categories', { method: 'POST' }),
}
