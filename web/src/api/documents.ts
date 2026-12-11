import { apiDownload, apiFetch, apiUpload, type UploadOptions } from './client'
import type {
  CategoryStudentOption,
  DocumentArchiveTerm,
  DocumentCategoryDetail,
  DocumentCategoryItem,
  DocumentCategoryRequest,
  DocumentItem,
  DocumentList,
  DocumentScope,
  DocumentStatus,
  DocumentType,
  DocumentView,
  StudentDocumentCategory,
  TermSeason,
} from './types'

export interface DocumentUploadInput {
  file: File
  /** Kategori seçilmediyse yalnızca "Other" (Diğer) */
  type: DocumentType
  /** Danışmanın açtığı kategoriye yükleniyorsa */
  categoryId?: number | null
  description: string | null
  /** "Düzeltme istendi" denen belgenin yerine gönderiliyorsa */
  replacesDocumentId: number | null
}

/** Liste süzgeçleri (8.6): kapsam (bu dönem / arşiv), kategori, tür, arşivde dönem. */
export interface DocumentListFilter {
  scope?: DocumentScope
  categoryId?: number
  type?: DocumentType
  academicYear?: string
  season?: TermSeason
}

function filterQuery(filter: DocumentListFilter | undefined): string {
  if (!filter) return ''
  const params = new URLSearchParams()
  if (filter.scope) params.set('scope', filter.scope)
  if (filter.categoryId) params.set('categoryId', String(filter.categoryId))
  if (filter.type) params.set('type', filter.type)
  if (filter.academicYear && filter.season) {
    params.set('academicYear', filter.academicYear)
    params.set('season', filter.season)
  }
  const text = params.toString()
  return text ? `&${text}` : ''
}

export const documentsApi = {
  list: (view: DocumentView, page = 1, pageSize = 20, studentId?: number, filter?: DocumentListFilter) =>
    apiFetch<DocumentList>(
      `/api/documents?view=${view}&page=${page}&pageSize=${pageSize}${studentId ? `&studentId=${studentId}` : ''}${filterQuery(filter)}`,
    ),
  archiveTerms: (studentId?: number) =>
    apiFetch<DocumentArchiveTerm[]>(`/api/documents/archive-terms${studentId ? `?studentId=${studentId}` : ''}`),
  upload: (input: DocumentUploadInput, options?: UploadOptions) => {
    const form = new FormData()
    form.append('file', input.file)
    form.append('type', input.type)
    if (input.categoryId) form.append('categoryId', String(input.categoryId))
    if (input.description) form.append('description', input.description)
    if (input.replacesDocumentId) form.append('replacesDocumentId', String(input.replacesDocumentId))
    return apiUpload<DocumentItem>('/api/documents', form, options)
  },
  file: (id: number, inline = false) => apiDownload(`/api/documents/${id}/file${inline ? '?inline=true' : ''}`),
  review: (id: number, status: Exclude<DocumentStatus, 'Pending'>, note: string | null) =>
    apiFetch<DocumentItem>(`/api/documents/${id}/review`, { method: 'POST', body: JSON.stringify({ status, note }) }),
  remove: (id: number) => apiFetch<void>(`/api/documents/${id}`, { method: 'DELETE' }),
}

/** Danışmanın açtığı belge kategorileri (8.6). */
export const documentCategoriesApi = {
  list: (includeArchived = false) =>
    apiFetch<DocumentCategoryItem[]>(`/api/document-categories${includeArchived === true ? '?includeArchived=true' : ''}`),
  get: (id: number) => apiFetch<DocumentCategoryDetail>(`/api/document-categories/${id}`),
  studentOptions: () => apiFetch<CategoryStudentOption[]>('/api/document-categories/student-options'),
  create: (request: DocumentCategoryRequest) =>
    apiFetch<DocumentCategoryDetail>('/api/document-categories', { method: 'POST', body: JSON.stringify(request) }),
  update: (id: number, request: DocumentCategoryRequest) =>
    apiFetch<DocumentCategoryDetail>(`/api/document-categories/${id}`, { method: 'PUT', body: JSON.stringify(request) }),
  close: (id: number) => apiFetch<DocumentCategoryDetail>(`/api/document-categories/${id}/close`, { method: 'POST' }),
  archive: (id: number) => apiFetch<DocumentCategoryDetail>(`/api/document-categories/${id}/archive`, { method: 'POST' }),
  remove: (id: number) => apiFetch<void>(`/api/document-categories/${id}`, { method: 'DELETE' }),
  /** Öğrenci: danışmanının ona açtığı kategoriler */
  forStudent: () => apiFetch<StudentDocumentCategory[]>('/api/student/document-categories'),
}
