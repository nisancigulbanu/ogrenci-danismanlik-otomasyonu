import type { DocumentItem, DocumentType } from '../api/types'

export const documentTypeLabels: Record<DocumentType, string> = {
  Internship: 'Staj belgesi',
  Petition: 'Dilekçe',
  CourseExemption: 'Ders muafiyet talebi',
  Other: 'Diğer',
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
