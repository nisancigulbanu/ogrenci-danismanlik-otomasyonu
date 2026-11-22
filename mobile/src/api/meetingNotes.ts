import { apiFetch } from './client'
import type { SharedNoteList } from './types'

/** Öğrencinin kendisiyle paylaşılan notları (ayrı uç nokta ve ayrı tip; takip ve uyarı alanı yok, K-74). */
export const meetingNotesApi = {
  listMine: (page = 1, pageSize = 10) =>
    apiFetch<SharedNoteList>(`/api/student/meeting-notes?page=${page}&pageSize=${pageSize}`),
}
