import type { Appointment, DayOfWeek, MeetingTopic, MeetingType } from '../api/types'
import { appointmentTopicLabel, formatDate, meetingTopicLabels, meetingTypeLabels } from './format'

/*
 * Randevu tarih ve saatleri sunucudan Türkiye duvar saati olarak gelir ("2026-10-28", "14:00:00").
 * Saat dilimi dönüşümü yapılmaz; tarihler UTC olarak yorumlanıp öyle biçimlenir (gün kaymasın diye).
 */

const utcDay = (isoDate: string) => new Date(`${isoDate.slice(0, 10)}T00:00:00Z`)
const weekdayLong = new Intl.DateTimeFormat('tr-TR', { weekday: 'long', timeZone: 'UTC' })
const dayMonthLong = new Intl.DateTimeFormat('tr-TR', { day: 'numeric', month: 'long', timeZone: 'UTC' })
const dayMonthShort = new Intl.DateTimeFormat('tr-TR', { day: 'numeric', month: 'short', timeZone: 'UTC' })
const monthYear = new Intl.DateTimeFormat('tr-TR', { month: 'long', year: 'numeric', timeZone: 'UTC' })

/** "14:00:00" → "14:00" */
export function formatTime(time: string): string {
  return time.slice(0, 5)
}

/** "2026-10-26" + 2 → "2026-10-28" */
export function addDays(isoDate: string, days: number): string {
  const date = utcDay(isoDate)
  date.setUTCDate(date.getUTCDate() + days)
  return date.toISOString().slice(0, 10)
}

/** "Çarşamba 28 Ekim" */
export function formatDayLong(date: string): string {
  const weekday = weekdayLong.format(utcDay(date))
  return `${weekday.charAt(0).toLocaleUpperCase('tr-TR')}${weekday.slice(1)} ${dayMonthLong.format(utcDay(date))}`
}

/** Seçilen saat kutusu: "Çarşamba 28 Ekim, 14:00–14:20" (tasarım 13). */
export function formatSlotLong(date: string, startTime: string, endTime: string): string {
  return `${formatDayLong(date)}, ${formatTime(startTime)}–${formatTime(endTime)}`
}

/** Tablodaki tarih: "28 Eki 2026, 11:00" */
export function formatAppointmentDateTime(date: string, startTime: string): string {
  return `${formatDate(date)}, ${formatTime(startTime)}`
}

/** "23 Eyl" (rozetlerde kısa gün) */
export function formatDayMonth(date: string): string {
  return dayMonthShort.format(utcDay(date))
}

/** Hafta başlığı, pazartesi–cuma: "26 – 30 Ekim 2026", ay değişirse "30 Kasım – 4 Aralık 2026". */
export function weekRangeLabel(weekStart: string): string {
  const start = utcDay(weekStart)
  const end = utcDay(addDays(weekStart, 4))
  if (start.getUTCMonth() === end.getUTCMonth()) {
    return `${start.getUTCDate()} – ${end.getUTCDate()} ${monthYear.format(end)}`
  }
  const startText = start.getUTCFullYear() === end.getUTCFullYear() ? dayMonthLong.format(start) : `${dayMonthLong.format(start)} ${start.getUTCFullYear()}`
  return `${startText} – ${dayMonthLong.format(end)} ${end.getUTCFullYear()}`
}

/** Randevuda seçilebilen görüşme türleri (telefon yok; tasarım 13). */
export const appointmentMeetingTypes: MeetingType[] = ['InPerson', 'Online']

export const workDays: DayOfWeek[] = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday']

export const dayOfWeekLabels: Record<DayOfWeek, string> = {
  Monday: 'Pazartesi',
  Tuesday: 'Salı',
  Wednesday: 'Çarşamba',
  Thursday: 'Perşembe',
  Friday: 'Cuma',
  Saturday: 'Cumartesi',
  Sunday: 'Pazar',
}

export interface AppointmentBadge {
  label: string
  tone: 'warning' | 'success' | 'neutral' | 'info'
}

/**
 * Durum rozeti. Yeşil = onaylandı; turuncu = dikkat (saat değişti, süresi doldu, sonuç bekliyor, gelmedi, reddedildi).
 * Renk tek başına anlam taşımaz; durum her zaman metinle yazılır.
 */
export function appointmentBadge(item: Pick<Appointment, 'effectiveStatus' | 'timeChanged' | 'date' | 'cancelledByRole'>): AppointmentBadge {
  switch (item.effectiveStatus) {
    case 'Pending':
      return { label: 'Onay bekliyor', tone: 'neutral' }
    case 'Proposed':
      return { label: `Saat değişti → ${formatDayMonth(item.date)}`, tone: 'warning' }
    case 'Approved':
      return { label: item.timeChanged ? `Onaylandı (${formatDayMonth(item.date)})` : 'Onaylandı', tone: 'success' }
    case 'Rejected':
      return { label: 'Reddedildi', tone: 'warning' }
    case 'Cancelled':
      return { label: item.cancelledByRole === 'System' ? 'İptal (danışman değişti)' : 'İptal edildi', tone: 'neutral' }
    case 'Completed':
      return { label: 'Tamamlandı', tone: 'neutral' }
    case 'NoShow':
      return { label: 'Gelmedi', tone: 'warning' }
    case 'Expired':
      return { label: 'Süresi doldu', tone: 'warning' }
    case 'AwaitingOutcome':
      return { label: 'Sonuç bekliyor', tone: 'warning' }
  }
}

/** "Ders seçimi · Yüz yüze"; "Diğer" konusunda başlıkla: "Diğer: Çift anadal başvurusu · Online" */
export function appointmentSubtitle(item: { topic: MeetingTopic; topicTitle?: string | null; meetingType: MeetingType }): string {
  return `${appointmentTopicLabel(item)} · ${meetingTypeLabels[item.meetingType]}`
}

/**
 * Randevudaki açıklamanın etiketi. Sunucu, iptal açıklamasını da danışman yanıtıyla aynı alanda (responseNote) tutar;
 * bu yüzden açıklamayı kimin yazdığı iptal edenin rolünden anlaşılır. Öğrencinin kendi iptal açıklaması
 * "Danışman notu" diye gösterilmemelidir.
 */
export function responseNoteLabel(item: Pick<Appointment, 'status' | 'cancelledByRole'>, viewer: 'student' | 'advisor'): string {
  const byStudent = item.status === 'Cancelled' && item.cancelledByRole === 'Student'
  if (viewer === 'student') return byStudent ? 'Açıklamanız' : 'Danışman notu'
  return byStudent ? 'Öğrencinin açıklaması' : 'Notunuz'
}

/** Tamamlanan randevudan görüşme notu formuna giden adres (tarih, tür, konu ve varsa başlık dolu açılır). */
export function newNotePath(item: Pick<Appointment, 'studentId' | 'date' | 'meetingType' | 'topic'> & { topicTitle?: string | null }): string {
  const params = new URLSearchParams({ not: 'yeni', tarih: item.date, tur: item.meetingType, konu: item.topic })
  if (item.topic === 'Other' && item.topicTitle) params.set('baslik', item.topicTitle)
  return `/ogrencilerim/${item.studentId}?${params.toString()}`
}

/** newNotePath'in tersi: adresteki değerler yalnızca geçerliyse kullanılır. */
export function newNoteValuesFrom(
  params: URLSearchParams,
): { meetingDate?: string; meetingType?: MeetingType; topic?: MeetingTopic; topicTitle?: string } | undefined {
  if (params.get('not') !== 'yeni') return undefined
  const date = params.get('tarih') ?? ''
  const type = params.get('tur') ?? ''
  const topic = params.get('konu') ?? ''
  const validTopic = topic in meetingTopicLabels ? (topic as MeetingTopic) : undefined
  const title = validTopic === 'Other' ? params.get('baslik')?.trim() || undefined : undefined
  return {
    meetingDate: /^\d{4}-\d{2}-\d{2}$/.test(date) ? date : undefined,
    meetingType: type in meetingTypeLabels ? (type as MeetingType) : undefined,
    topic: validTopic,
    topicTitle: title,
  }
}

/** Öğrenci detayındaki randevu kartının tarih filtresi. */
export type AppointmentDatePreset = 'all' | 'last7' | 'last30' | 'custom'

export const appointmentDatePresetLabels: Record<AppointmentDatePreset, string> = {
  all: 'Tümü',
  last7: 'Son 7 gün',
  last30: 'Son 30 gün',
  custom: 'Tarih aralığı',
}

/** Haftanın pazartesisi: "2026-12-17" (perşembe) → "2026-12-14" (haftalık takvim, Salı revizyonu madde 5). */
export function mondayOf(isoDate: string): string {
  const weekday = new Date(`${isoDate}T00:00:00Z`).getUTCDay() // 0 = pazar
  return addDaysIso(isoDate, weekday === 0 ? -6 : 1 - weekday)
}

/** "14:20:00" → gün içindeki dakika (860). */
export function minutesOfDay(time: string): number {
  const [h, m] = time.split(':').map(Number)
  return h * 60 + m
}

/** ISO tarihe (YYYY-MM-DD) gün ekler; saat dilimi kaymasın diye UTC üzerinden hesaplanır. */
export function addDaysIso(isoDate: string, days: number): string {
  const date = new Date(`${isoDate}T00:00:00Z`)
  date.setUTCDate(date.getUTCDate() + days)
  return date.toISOString().slice(0, 10)
}

/**
 * Seçilen filtreye göre API'ye gidecek aralık (iki uç dahil). "Son 7 gün" bugün ve önceki 7 günü kapsar.
 * Tarih aralığında boş bırakılan uç sınırsızdır.
 */
export function appointmentDateRange(
  preset: AppointmentDatePreset,
  custom: { from: string; to: string },
  today: string,
): { from?: string; to?: string } {
  switch (preset) {
    case 'all':
      return {}
    case 'last7':
      return { from: addDaysIso(today, -7), to: today }
    case 'last30':
      return { from: addDaysIso(today, -30), to: today }
    case 'custom':
      return { from: custom.from || undefined, to: custom.to || undefined }
  }
}
