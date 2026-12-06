import type { AssignmentSource, EducationType, MeetingTopic, MeetingType, StudentStatus } from '../api/types'

/** GANO bölümün risk eşiğinin altında mı? Eşik sunucudan gelir (bölüm ayarı); eşitlik risk değildir. */
export function isGpaBelow(gpa: number | null | undefined, threshold: number): boolean {
  return gpa !== null && gpa !== undefined && gpa < threshold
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

const localDate = new Intl.DateTimeFormat('tr-TR', { day: 'numeric', month: 'short', year: 'numeric' })

/** UTC zaman → kullanıcının yerel gününe göre "14 Eki 2026" */
export function formatLocalDate(isoDateTime: string): string {
  return localDate.format(new Date(isoDateTime))
}

const localTime = new Intl.DateTimeFormat('tr-TR', { hour: '2-digit', minute: '2-digit' })

/** UTC zaman → kullanıcının yerel saatiyle, yıllı: "22 Kas 2026, 02:00" */
export function formatDateTimeWithYear(isoDateTime: string): string {
  const date = new Date(isoDateTime)
  return `${localDate.format(date)}, ${localTime.format(date)}`
}

/** UTC zaman → kullanıcının yerel saatiyle "17 Kas 03:00" */
export function formatDateTime(isoDateTime: string): string {
  return shortDateTime.format(new Date(isoDateTime))
}

export const studentStatusLabels: Record<StudentStatus, string> = {
  Active: 'Aktif',
  Frozen: 'Kayıt donduruldu',
  Graduated: 'Mezun',
  Withdrawn: 'Kaydı silindi',
  Erasmus: 'Erasmus',
  Farabi: 'Farabi',
  Mevlana: 'Mevlana',
  TransferredOut: 'Yatay geçiş',
  DisciplinarySuspension: 'Disiplin uzaklaştırması',
}

/** OBİS öğretim türü. */
export const educationTypeLabels: Record<EducationType, string> = {
  Day: 'I. öğretim',
  Evening: 'II. öğretim',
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

/** Randevu konusu; "Diğer" seçilip başlık yazıldıysa başlıkla birlikte: "Diğer: Çift anadal başvurusu" (8.1). */
export function appointmentTopicLabel(item: { topic: MeetingTopic; topicTitle?: string | null }): string {
  return item.topic === 'Other' && item.topicTitle ? `${meetingTopicLabels.Other}: ${item.topicTitle}` : meetingTopicLabels[item.topic]
}

/** Atamanın kaynağı: OBİS senkronizasyonu veya bölüm yetkilisinin elle ataması. */
export const assignmentSourceLabels: Record<AssignmentSource, string> = {
  Obis: 'OBS',
  // 6.2 öncesinde bölüm yetkilisinin elle yaptığı atama; yalnızca geçmişte görünür
  Manual: 'Elle (eski)',
}

/** "Doç. Dr. Ali Demir" */
export function advisorFullName(advisor: { title: string; firstName: string; lastName: string }): string {
  return `${advisor.title} ${advisor.firstName} ${advisor.lastName}`
}

/** Kullanıcının yerel saatine göre bugünün tarihi: "2026-11-18" (tarih alanlarının varsayılanı ve üst sınırı). */
/**
 * Türkçe ayrılma hâli eki: son ünlüye göre -den/-dan (büyük ünlü uyumu), sert ünsüzden sonra -ten/-tan.
 * "öğrenci" → "öğrenciden", "randevu" → "randevudan", "talep" → "talepten", "not" → "nottan".
 */
export function withAblative(word: string): string {
  const lower = word.toLocaleLowerCase('tr-TR')
  const lastVowel = [...lower].reverse().find((c) => 'aeıioöuü'.includes(c))
  const vowel = lastVowel !== undefined && 'aıou'.includes(lastVowel) ? 'a' : 'e'
  const consonant = 'fstkçşhp'.includes(lower.at(-1) ?? '') ? 't' : 'd'
  return `${word}${consonant}${vowel}n`
}

export function todayIsoDate(now: Date = new Date()): string {
  const pad = (n: number) => String(n).padStart(2, '0')
  return `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(now.getDate())}`
}

const longDate = new Intl.DateTimeFormat('tr-TR', { day: 'numeric', month: 'long', year: 'numeric', timeZone: 'UTC' })
const weekdayLong = new Intl.DateTimeFormat('tr-TR', { weekday: 'long', timeZone: 'UTC' })
const weekdayShort = new Intl.DateTimeFormat('tr-TR', { weekday: 'short', timeZone: 'UTC' })

const utcDay = (isoDate: string) => new Date(`${isoDate.slice(0, 10)}T00:00:00Z`)

/** "2026-11-20" → "20 Kasım 2026, Cuma" (panel başlığı, tasarım). */
export function formatLongDateWithWeekday(isoDate: string): string {
  return `${longDate.format(utcDay(isoDate))}, ${weekdayLong.format(utcDay(isoDate))}`
}

/** "2026-11-20" → { weekday: "CUM", day: "20" } (takvim kutusu, tasarım: "PZT 26"). */
export function calendarBoxParts(isoDate: string): { weekday: string; day: string } {
  return {
    weekday: weekdayShort.format(utcDay(isoDate)).replace('.', '').toLocaleUpperCase('tr-TR'),
    day: String(utcDay(isoDate).getUTCDate()),
  }
}
