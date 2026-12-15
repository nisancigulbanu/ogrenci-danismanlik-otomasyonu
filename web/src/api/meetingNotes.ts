import { appendDates, type MeetingExportDates } from '../lib/meetingExport'
import { apiDownload, apiFetch } from './client'
import { toQueryParams, type StudentListParams } from './students'
import type { MeetingNote, MeetingNoteList, MeetingNoteRequest, SharedNoteList } from './types'

export const meetingNotesApi = {
  /** Öğrencinin kendisiyle paylaşılan notları (takip ve uyarı bilgisi içermez). */
  listMine: (page = 1, pageSize = 10) =>
    apiFetch<SharedNoteList>(`/api/student/meeting-notes?page=${page}&pageSize=${pageSize}`),
  list: (studentId: number, page = 1, pageSize = 20) =>
    apiFetch<MeetingNoteList>(`/api/students/${studentId}/meeting-notes?page=${page}&pageSize=${pageSize}`),
  create: (studentId: number, request: MeetingNoteRequest) =>
    apiFetch<MeetingNote>(`/api/students/${studentId}/meeting-notes`, { method: 'POST', body: JSON.stringify(request) }),
  update: (id: number, request: MeetingNoteRequest) =>
    apiFetch<MeetingNote>(`/api/meeting-notes/${id}`, { method: 'PUT', body: JSON.stringify(request) }),
  remove: (id: number) => apiFetch<void>(`/api/meeting-notes/${id}`, { method: 'DELETE' }),
  /** Listedeki filtreli öğrencilerin görüşmeleri, Excel (8.4): listeyle aynı filtreler, sayfalama yok. */
  exportForList: (params: StudentListParams, dates: MeetingExportDates) => {
    const { page: _page, pageSize: _pageSize, ...filters } = params
    const query = appendDates(toQueryParams(filters), dates).toString()
    return apiDownload(`/api/students/meeting-notes/export${query ? `?${query}` : ''}`)
  },
  /** Tek görüşmenin tutanağı, okul logolu PDF (Salı revizyonu, madde 4). */
  minutes: (noteId: number) => apiDownload(`/api/meeting-notes/${noteId}/minutes`),
  /** Öğrencinin tüm görüşme tutanakları: tek PDF ya da her biri ayrı PDF olan ZIP. */
  allMinutes: (studentId: number, format: 'pdf' | 'zip') =>
    apiDownload(`/api/students/${studentId}/meeting-notes/minutes${format === 'zip' ? '?format=zip' : ''}`),
  /** Tek öğrencinin görüşmeleri, Excel (8.4). */
  exportForStudent: (studentId: number, dates: MeetingExportDates) => {
    const query = appendDates(new URLSearchParams(), dates).toString()
    return apiDownload(`/api/students/${studentId}/meeting-notes/export${query ? `?${query}` : ''}`)
  },
}
