import * as Sharing from 'expo-sharing'
import { apiDownloadToCache, apiFetch, apiUpload, type UploadOptions } from './client'
import type {
  CategoryStudentOption,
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
} from './types'

/** Telefonda seçilen dosya (expo-document-picker sonucu). */
export interface PickedFile {
  uri: string
  name: string
  size: number
  mimeType: string
}

export interface DocumentUploadInput {
  file: PickedFile
  /** Kategori seçilmediyse yalnızca "Other" (Diğer) */
  type: DocumentType
  /** Danışmanın açtığı kategoriye yükleniyorsa (8.6) */
  categoryId?: number | null
  description: string | null
  /** "Düzeltme istendi" denen belgenin yerine gönderiliyorsa */
  replacesDocumentId: number | null
}

/** Liste süzgeçleri (8.6). Mobilde arşiv yok; listeler "bu dönem" (Current) ile istenir. */
export interface DocumentListFilter {
  scope?: DocumentScope
  categoryId?: number
  type?: DocumentType
}

function filterQuery(filter: DocumentListFilter | undefined): string {
  if (!filter) return ''
  return (
    (filter.scope ? `&scope=${filter.scope}` : '') +
    (filter.categoryId ? `&categoryId=${filter.categoryId}` : '') +
    (filter.type ? `&type=${filter.type}` : '')
  )
}

/** Web'deki web/src/api/documents.ts ile aynı uç noktalar. Yetki ve bayraklar sunucudadır. */
export const documentsApi = {
  /** studentId: danışman öğrenci detayında yalnızca o öğrencinin belgelerini ister (yetki sunucuda). */
  list: (view: DocumentView, page = 1, pageSize = 20, studentId?: number, filter?: DocumentListFilter) =>
    apiFetch<DocumentList>(
      `/api/documents?view=${view}&page=${page}&pageSize=${pageSize}${studentId ? `&studentId=${studentId}` : ''}${filterQuery(filter)}`,
    ),
  upload: (input: DocumentUploadInput, options?: UploadOptions) => {
    const form = new FormData()
    // React Native'de dosya, içeriği yerine adresiyle eklenir; gövdeyi ağ katmanı okur
    form.append('file', { uri: input.file.uri, name: input.file.name, type: input.file.mimeType } as unknown as Blob)
    form.append('type', input.type)
    if (input.categoryId) form.append('categoryId', String(input.categoryId))
    if (input.description) form.append('description', input.description)
    if (input.replacesDocumentId) form.append('replacesDocumentId', String(input.replacesDocumentId))
    return apiUpload<DocumentItem>('/api/documents', form, options)
  },
  remove: (id: number) => apiFetch<void>(`/api/documents/${id}`, { method: 'DELETE' }),
  /** Danışman: "İncelendi" veya notlu "Düzeltme istendi" */
  review: (id: number, status: Exclude<DocumentStatus, 'Pending'>, note: string | null) =>
    apiFetch<DocumentItem>(`/api/documents/${id}/review`, { method: 'POST', body: JSON.stringify({ status, note }) }),
}

/** Danışmanın açtığı belge kategorileri (8.6; web'deki documentCategoriesApi). */
export const documentCategoriesApi = {
  list: () => apiFetch<DocumentCategoryItem[]>('/api/document-categories'),
  get: (id: number) => apiFetch<DocumentCategoryDetail>(`/api/document-categories/${id}`),
  studentOptions: () => apiFetch<CategoryStudentOption[]>('/api/document-categories/student-options'),
  create: (request: DocumentCategoryRequest) =>
    apiFetch<DocumentCategoryDetail>('/api/document-categories', { method: 'POST', body: JSON.stringify(request) }),
  update: (id: number, request: DocumentCategoryRequest) =>
    apiFetch<DocumentCategoryDetail>(`/api/document-categories/${id}`, { method: 'PUT', body: JSON.stringify(request) }),
  close: (id: number) => apiFetch<DocumentCategoryDetail>(`/api/document-categories/${id}/close`, { method: 'POST' }),
  remove: (id: number) => apiFetch<void>(`/api/document-categories/${id}`, { method: 'DELETE' }),
  /** Öğrenci: danışmanının ona açtığı kategoriler */
  forStudent: () => apiFetch<StudentDocumentCategory[]>('/api/student/document-categories'),
}

/**
 * Belgeyi açar: önbelleğe indirir, sonra telefonun "Birlikte aç / Paylaş" sayfasını gösterir (PDF görüntüleyici,
 * galeri vb.). İndirme sunucuda audit'e yazılır. Paylaşım desteklenmiyorsa hata verilir.
 */
export async function openDocument(item: Pick<DocumentItem, 'id' | 'fileName' | 'contentType'>): Promise<void> {
  const uri = await apiDownloadToCache(`/api/documents/${item.id}/file`, item.fileName)
  if (!(await Sharing.isAvailableAsync())) {
    throw new Error('Bu cihazda dosya açılamıyor.')
  }
  await Sharing.shareAsync(uri, { mimeType: item.contentType, dialogTitle: item.fileName })
}
