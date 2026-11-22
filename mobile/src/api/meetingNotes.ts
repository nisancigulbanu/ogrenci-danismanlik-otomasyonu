import { apiFetch } from './client'
import type { MeetingNote, MeetingNoteList, MeetingNoteRequest, SharedNoteList } from './types'

export const meetingNotesApi = {
  /** Öğrencinin kendisiyle paylaşılan notları (ayrı uç nokta ve ayrı tip; takip ve uyarı alanı yok, K-74). */
  listMine: (page = 1, pageSize = 10) =>
    apiFetch<SharedNoteList>(`/api/student/meeting-notes?page=${page}&pageSize=${pageSize}`),
  /** Danışman: öğrencinin tüm görüşme notları. */
  list: (studentId: number, page = 1, pageSize = 10) =>
    apiFetch<MeetingNoteList>(`/api/students/${studentId}/meeting-notes?page=${page}&pageSize=${pageSize}`),
  create: (studentId: number, request: MeetingNoteRequest) =>
    apiFetch<MeetingNote>(`/api/students/${studentId}/meeting-notes`, { method: 'POST', body: JSON.stringify(request) }),
  update: (id: number, request: MeetingNoteRequest) =>
    apiFetch<MeetingNote>(`/api/meeting-notes/${id}`, { method: 'PUT', body: JSON.stringify(request) }),
  remove: (id: number) => apiFetch<void>(`/api/meeting-notes/${id}`, { method: 'DELETE' }),
}
