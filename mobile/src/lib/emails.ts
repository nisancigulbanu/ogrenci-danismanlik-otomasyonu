import type { EmailAddressChoice, EmailStatus } from '../api/types'

/** Sunucudaki sınırlarla aynı (EmailRules). */
export const SUBJECT_MAX = 150
export const BODY_MAX = 5000

/** Okul = OBİS'teki kurumsal adres; kişisel = gönderilmiş bilgi formundaki adres (yoksa okul adresine gider). */
export const addressChoiceOptions: { value: EmailAddressChoice; label: string }[] = [
  { value: 'School', label: 'Okul maili' },
  { value: 'Personal', label: 'Kişisel mail' },
  { value: 'Both', label: 'İkisi' },
]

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

/** Metnin sonuna alan ekler ({ad} …); mobilde imleç konumu alınmaz, araya boşluk konur. */
export function appendPlaceholder(text: string, key: string): string {
  const token = `{${key}}`
  if (!text) return token
  return /\s$/.test(text) ? text + token : `${text} ${token}`
}

/** İstemci tarafı ön denetim (asıl kurallar sunucuda). */
export function validateEmail(subject: string, body: string): { subject?: string; body?: string } {
  return {
    subject: subject.trim() ? (/[\r\n]/.test(subject) ? 'Konu tek satır olmalı.' : undefined) : 'Mailin konusunu yazın.',
    body: body.trim() ? undefined : 'Mailin metnini yazın.',
  }
}
