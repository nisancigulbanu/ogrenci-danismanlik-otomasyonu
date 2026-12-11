import type { CategorySubmissionStatus, DocumentCategoryState, DocumentItem, DocumentType } from '../api/types'
import { formatDate } from './format'

/** Tür adları. Staj / Dilekçe / Ders muafiyeti yalnızca eski belgelerde görünür; yeni yükleme kategori ya da "Diğer" (8.6). */
export const documentTypeLabels: Record<DocumentType, string> = {
  Internship: 'Staj belgesi',
  Petition: 'Dilekçe',
  CourseExemption: 'Ders muafiyet talebi',
  Other: 'Diğer',
  Category: 'Belge',
}

/** Listede görünen belge adı: kategoriye yüklendiyse kategorinin adı, "Diğer" ise açıklamasıyla birlikte türü. */
export function documentLabel(item: Pick<DocumentItem, 'type' | 'categoryName'> & { description?: string | null }): string {
  if (item.type === 'Category' && item.categoryName) return item.categoryName
  if (item.type === 'Other' && item.description?.trim()) return `Diğer: ${item.description.trim()}`
  return documentTypeLabels[item.type]
}

export const CATEGORY_NAME_MAX = 100

/** Kategori durumu rozeti: açık yeşil, yakında nötr, kapandı nötr (renk tek başına anlam taşımaz, metin de var). */
export function categoryStateBadge(state: DocumentCategoryState): DocumentBadge {
  switch (state) {
    case 'Open':
      return { label: 'Açık', tone: 'success' }
    case 'Upcoming':
      return { label: 'Yakında', tone: 'info' }
    case 'Closed':
      return { label: 'Kapandı', tone: 'neutral' }
  }
}

/** Öğrencinin kategorideki durumu; yüklemedi turuncu (danışmanın takip edeceği). */
export function submissionBadge(status: CategorySubmissionStatus): DocumentBadge {
  switch (status) {
    case 'NotSubmitted':
      return { label: 'Yüklemedi', tone: 'warning' }
    case 'Pending':
      return { label: 'Bekliyor', tone: 'neutral' }
    case 'Reviewed':
      return { label: 'İncelendi', tone: 'success' }
    case 'CorrectionRequested':
      return { label: 'Düzeltme istendi', tone: 'warning' }
  }
}

/** "1 Haz 2027 – 30 Eyl 2027" ya da tek günse "1 Haz 2027" */
export function categoryDateRange(opensOn: string, closesOn: string): string {
  return opensOn === closesOn ? formatDate(opensOn) : `${formatDate(opensOn)} – ${formatDate(closesOn)}`
}

/** Sunucuyla aynı sınırlar (asıl denetim sunucuda; burada kullanıcıya hızlı geri bildirim için). */
export const MAX_FILE_BYTES = 10 * 1024 * 1024
export const DESCRIPTION_MAX = 300
export const ACCEPTED_EXTENSIONS = ['.pdf', '.jpg', '.jpeg', '.png']
export const ACCEPT_ATTRIBUTE = '.pdf,.jpg,.jpeg,.png,application/pdf,image/jpeg,image/png'

/** "1.2 MB", "350 KB" */
export function formatFileSize(bytes: number): string {
  if (bytes >= 1024 * 1024) return `${(bytes / (1024 * 1024)).toFixed(1)} MB`
  return `${Math.max(1, Math.round(bytes / 1024))} KB`
}

/** Dosya rozeti: "PDF", "JPG", "PNG" */
export function fileKindLabel(fileName: string): string {
  const extension = fileName.slice(fileName.lastIndexOf('.') + 1).toUpperCase()
  return extension === 'JPEG' ? 'JPG' : extension
}

/** İstemci tarafı ön kontrol: uzantı ve boyut. İçeriğin gerçekten PDF/JPG/PNG olduğu sunucuda denetlenir. */
export function checkFile(file: Pick<File, 'name' | 'size'>): string | null {
  const name = file.name.toLowerCase()
  if (!ACCEPTED_EXTENSIONS.some((extension) => name.endsWith(extension))) {
    return 'Yalnızca PDF, JPG veya PNG dosyası yüklenebilir.'
  }
  if (file.size === 0) return 'Dosya boş.'
  if (file.size > MAX_FILE_BYTES) return 'Dosya en fazla 10 MB olabilir.'
  return null
}

export interface DocumentBadge {
  label: string
  tone: 'warning' | 'success' | 'neutral' | 'info'
}

/** Durum rozeti; yeşil = incelendi, turuncu = düzeltme istendi. Anlam her zaman metinle de verilir. */
export function documentBadge(item: Pick<DocumentItem, 'effectiveStatus'>): DocumentBadge {
  switch (item.effectiveStatus) {
    case 'Pending':
      return { label: 'Bekliyor', tone: 'neutral' }
    case 'Reviewed':
      return { label: 'İncelendi', tone: 'success' }
    case 'CorrectionRequested':
      return { label: 'Düzeltme istendi', tone: 'warning' }
    case 'Replaced':
      return { label: 'Yerine yenisi gönderildi', tone: 'neutral' }
  }
}

/** Blob'u verilen adla kaydeder. */
export function saveBlob(blob: Blob, fileName: string): void {
  const url = URL.createObjectURL(blob)
  const link = document.createElement('a')
  link.href = url
  link.download = fileName
  document.body.appendChild(link)
  link.click()
  link.remove()
  setTimeout(() => URL.revokeObjectURL(url), 1000)
}

/**
 * Dosyayı yeni sekmede açar (PDF ve resimler tarayıcıda görüntülenir). Sekme tıklama anında açılır, dosya gelince
 * içeriği gösterilir; aksi halde tarayıcı, beklemeden sonra açılan pencereyi açılır pencere sanıp engeller.
 */
export async function openInNewTab(load: () => Promise<Blob>, fileName: string): Promise<void> {
  const tab = window.open('', '_blank')
  try {
    const blob = await load()
    if (!tab) {
      // Sekme açılamadıysa (engellendi) dosya indirilir
      saveBlob(blob, fileName)
      return
    }
    const url = URL.createObjectURL(blob)
    tab.location.href = url
    setTimeout(() => URL.revokeObjectURL(url), 60_000)
  } catch (error) {
    tab?.close()
    throw error
  }
}
