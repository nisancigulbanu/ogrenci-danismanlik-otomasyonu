import type { EmailAddressChoice, EmailAddressSource, EmailBatchItem, EmailStatus } from '../api/types'

/** Sunucudaki sınırlarla aynı (EmailRules). */
export const SUBJECT_MAX = 150
export const BODY_MAX = 5000

/** Mailin gideceği adres (8.7; okul = OBİS'teki kurumsal adres, kişisel = gönderilmiş bilgi formundaki adres). */
export const addressChoiceOptions: { value: EmailAddressChoice; label: string }[] = [
  { value: 'School', label: 'Okul maili' },
  { value: 'Personal', label: 'Kişisel mail' },
  { value: 'Both', label: 'İkisi' },
]

export const addressChoiceLabels: Record<EmailAddressChoice, string> = {
  School: 'Okul maili',
  Personal: 'Kişisel mail',
  Both: 'Okul ve kişisel mail',
}

/** Adresin kaynağı (8.8): okul = OBİS, kişisel = bilgi formu, elle = danışmanın tek öğrenciye yazarken girdiği. */
export const addressSourceLabels: Record<EmailAddressSource, string> = {
  School: 'Okul',
  Personal: 'Kişisel',
  Manual: 'Elle girilen',
}

/** Elle girilen adresin ön denetimi: tek, boşluksuz adres ve alan adında nokta (asıl denetim sunucuda). */
export function validateManualAddress(address: string): string | undefined {
  const text = address.trim()
  if (!text) return 'Mail adresini yazın.'
  return /^[^\s@,;<>]+@[^\s@,;<>]+\.[^\s@,;<>.]+$/.test(text) ? undefined : 'Geçerli bir mail adresi yazın (ör. ad@ornek.com).'
}

export function emailStatusBadge(status: EmailStatus): { label: string; tone: 'success' | 'warning' | 'neutral' } {
  switch (status) {
    case 'Sent':
      return { label: 'Gönderildi', tone: 'success' }
    case 'Failed':
      return { label: 'Gönderilemedi', tone: 'warning' }
    default:
      return { label: 'Gönderiliyor', tone: 'neutral' }
  }
}

/** Gönderimin özet durumu: "12 gönderildi · 1 gönderilemedi". */
export function batchSummary(batch: Pick<EmailBatchItem, 'sentCount' | 'pendingCount' | 'failedCount'>): string {
  const parts = [`${batch.sentCount} gönderildi`]
  if (batch.pendingCount > 0) parts.push(`${batch.pendingCount} gönderiliyor`)
  if (batch.failedCount > 0) parts.push(`${batch.failedCount} gönderilemedi`)
  return parts.join(' · ')
}

/**
 * Metne alan ekler ({ad} …): imleç konumuna, yoksa sona. Yeni metni ve imlecin yeni konumunu döndürür.
 */
export function insertPlaceholder(text: string, key: string, selectionStart?: number | null, selectionEnd?: number | null) {
  const token = `{${key}}`
  const start = selectionStart ?? text.length
  const end = selectionEnd ?? start
  return { text: text.slice(0, start) + token + text.slice(end), cursor: start + token.length }
}

/** İstemci tarafı ön denetim (asıl kurallar sunucuda). */
export function validateContent(subject: string, body: string): { subject?: string; body?: string } {
  return {
    subject: subject.trim() ? (/[\r\n]/.test(subject) ? 'Konu tek satır olmalı.' : undefined) : 'Mailin konusunu yazın.',
    body: body.trim() ? undefined : 'Mailin metnini yazın.',
  }
}
