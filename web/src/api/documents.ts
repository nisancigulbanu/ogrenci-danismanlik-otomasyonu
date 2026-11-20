import { apiDownload, apiFetch, apiUpload, type UploadOptions } from './client'
import type { DocumentItem, DocumentList, DocumentStatus, DocumentType, DocumentView } from './types'

export interface DocumentUploadInput {
  file: File
  type: DocumentType
  description: string | null
  /** "Düzeltme istendi" denen belgenin yerine gönderiliyorsa */
  replacesDocumentId: number | null
}

export const documentsApi = {
  list: (view: DocumentView, page = 1, pageSize = 20, studentId?: number) =>
    apiFetch<DocumentList>(
      `/api/documents?view=${view}&page=${page}&pageSize=${pageSize}${studentId ? `&studentId=${studentId}` : ''}`,
    ),
  upload: (input: DocumentUploadInput, options?: UploadOptions) => {
    const form = new FormData()
    form.append('file', input.file)
    form.append('type', input.type)
    if (input.description) form.append('description', input.description)
    if (input.replacesDocumentId) form.append('replacesDocumentId', String(input.replacesDocumentId))
    return apiUpload<DocumentItem>('/api/documents', form, options)
  },
  file: (id: number, inline = false) => apiDownload(`/api/documents/${id}/file${inline ? '?inline=true' : ''}`),
  review: (id: number, status: Exclude<DocumentStatus, 'Pending'>, note: string | null) =>
    apiFetch<DocumentItem>(`/api/documents/${id}/review`, { method: 'POST', body: JSON.stringify({ status, note }) }),
  remove: (id: number) => apiFetch<void>(`/api/documents/${id}`, { method: 'DELETE' }),
}
