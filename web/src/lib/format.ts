import type { AssignmentSource, MeetingTopic, MeetingType, StudentStatus } from '../api/types'

/**
 * Akademik risk eşiği. Şimdilik sabit; 2.3'te uyarı eşikleri yönetici ayarlarından gelecek.
 */
export const GPA_RISK_THRESHOLD = 2.0

/** Mezuniyet AKTS'si (listede "x / 240"). Detay ekranı değeri sunucudan alır; 2.4'te müfredattan gelecek. */
export const DEFAULT_GRADUATION_ECTS = 240

export function isGpaAtRisk(gpa: number | null | undefined): boolean {
  return gpa !== null && gpa !== undefined && gpa < GPA_RISK_THRESHOLD
}

/** Not ortalaması iki basamakla ve ondalık noktayla: 1.84 (tasarım kuralı). */
export function formatGpa(gpa: number | null | undefined): string {
  return gpa === null || gpa === undefined ? '—' : gpa.toFixed(2)
}

const shortDate = new Intl.DateTimeFormat('tr-TR', { day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC' })
const monthYear = new Intl.DateTimeFormat('tr-TR', { month: 'long', year: 'numeric', timeZone: 'UTC' })
const shortDateTime = new Intl.DateTimeFormat('tr-TR', { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' })

/** "2026-10-14" → "14 Eki 2026" (yalnızca tarih; saat dilimi kaymasın diye UTC olarak yorumlanır). */
export function formatDate(isoDate: string): string {
  return shortDate.format(new Date(`${isoDate.slice(0, 10)}T00:00:00Z`))
}

/** "2022-09-01" → "Eylül 2022" */
export function formatMonthYear(isoDate: string): string {
  return monthYear.format(new Date(`${isoDate.slice(0, 10)}T00:00:00Z`))
}

/** UTC zaman → kullanıcının yerel saatiyle "17 Kas 03:00" */
export function formatDateTime(isoDateTime: string): string {
  return shortDateTime.format(new Date(isoDateTime))
}

export const studentStatusLabels: Record<StudentStatus, string> = {
  Active: 'Aktif',
  Frozen: 'Kayıt donduruldu',
  Graduated: 'Mezun',
  Withdrawn: 'İlişiği kesildi',
}

export const meetingTypeLabels: Record<MeetingType, string> = {
  InPerson: 'Yüz yüze',
  Online: 'Online',
  Phone: 'Telefon',
}

export const meetingTopicLabels: Record<MeetingTopic, string> = {
  AcademicStatus: 'Akademik durum',
  CourseSelection: 'Ders seçimi',
  Internship: 'Staj',
  Career: 'Kariyer',
  Personal: 'Kişisel / motivasyon',
  Other: 'Diğer',
}

/** Atamanın kaynağı: OBİS senkronizasyonu veya bölüm yetkilisinin elle ataması. */
export const assignmentSourceLabels: Record<AssignmentSource, string> = {
  Obis: 'OBS',
  Manual: 'Elle',
}

/** "Doç. Dr. Ali Demir" */
export function advisorFullName(advisor: { title: string; firstName: string; lastName: string }): string {
  return `${advisor.title} ${advisor.firstName} ${advisor.lastName}`
}

/** Kullanıcının yerel saatine göre bugünün tarihi: "2026-11-18" (tarih alanlarının varsayılanı ve üst sınırı). */
export function todayIsoDate(now: Date = new Date()): string {
  const pad = (n: number) => String(n).padStart(2, '0')
  return `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(now.getDate())}`
}
