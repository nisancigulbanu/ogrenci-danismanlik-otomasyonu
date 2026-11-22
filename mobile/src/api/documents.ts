import * as Sharing from 'expo-sharing'
import { apiDownloadToCache, apiFetch, apiUpload, type UploadOptions } from './client'
import type { DocumentItem, DocumentList, DocumentType, DocumentView } from './types'

/** Telefonda seçilen dosya (expo-document-picker sonucu). */
export interface PickedFile {
  uri: string
  name: string
  size: number
  mimeType: string
}

export interface DocumentUploadInput {
  file: PickedFile
  type: DocumentType
  description: string | null
  /** "Düzeltme istendi" denen belgenin yerine gönderiliyorsa */
  replacesDocumentId: number | null
}

/** Web'deki web/src/api/documents.ts ile aynı uç noktalar (öğrencinin kullandığı kısım). */
export const documentsApi = {
  list: (view: DocumentView, page = 1, pageSize = 20) =>
    apiFetch<DocumentList>(`/api/documents?view=${view}&page=${page}&pageSize=${pageSize}`),
  upload: (input: DocumentUploadInput, options?: UploadOptions) => {
    const form = new FormData()
    // React Native'de dosya, içeriği yerine adresiyle eklenir; gövdeyi ağ katmanı okur
    form.append('file', { uri: input.file.uri, name: input.file.name, type: input.file.mimeType } as unknown as Blob)
    form.append('type', input.type)
    if (input.description) form.append('description', input.description)
    if (input.replacesDocumentId) form.append('replacesDocumentId', String(input.replacesDocumentId))
    return apiUpload<DocumentItem>('/api/documents', form, options)
  },
  remove: (id: number) => apiFetch<void>(`/api/documents/${id}`, { method: 'DELETE' }),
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
