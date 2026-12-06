import type { CurrentTerm } from '../api/types'
import { todayIsoDate } from './format'

/** Görüşmeler Excel'inin tarih aralığı seçimi (8.4). */
export type MeetingExportRange = 'term' | 'year' | 'all' | 'custom'

export interface MeetingExportDates {
  from?: string
  to?: string
}

/** Pencerede gösterilen seçenekler; dönem tanımlı değilse "Bu dönem" yoktur. */
export function meetingExportRangeOptions(term: CurrentTerm | null | undefined): { value: MeetingExportRange; label: string }[] {
  return [
    ...(term ? [{ value: 'term' as const, label: `Bu dönem (${term.label})` }] : []),
    { value: 'year', label: 'Son 12 ay' },
    { value: 'all', label: 'Tümü' },
    { value: 'custom', label: 'Tarih aralığı' },
  ]
}

/** Varsayılan: bu dönem; dönem tanımlı değilse son 12 ay. */
export function defaultMeetingExportRange(term: CurrentTerm | null | undefined): MeetingExportRange {
  return term ? 'term' : 'year'
}

/**
 * Seçimi sunucuya gidecek from/to'ya (yyyy-MM-dd) çevirir. "Tarih aralığı"nda iki uç da isteğe bağlıdır; başlangıç
 * bitişten sonraysa hata döner (sunucu da aynı kuralla 400 verir).
 */
export function meetingExportDates(
  range: MeetingExportRange,
  term: CurrentTerm | null | undefined,
  custom: MeetingExportDates,
  now: Date = new Date(),
): { dates?: MeetingExportDates; error?: string } {
  switch (range) {
    case 'term':
      return term ? { dates: { from: term.startDate, to: term.endDate } } : { dates: {} }
    case 'year': {
      const start = new Date(now.getFullYear() - 1, now.getMonth(), now.getDate())
      return { dates: { from: todayIsoDate(start), to: todayIsoDate(now) } }
    }
    case 'all':
      return { dates: {} }
    case 'custom': {
      const from = custom.from || undefined
      const to = custom.to || undefined
      if (from && to && from > to) return { error: 'Başlangıç tarihi bitiş tarihinden sonra olamaz.' }
      return { dates: { from, to } }
    }
  }
}

/** Sorgu metnine from/to ekler (boş olanlar eklenmez). */
export function appendDates(query: URLSearchParams, dates: MeetingExportDates): URLSearchParams {
  if (dates.from) query.set('from', dates.from)
  if (dates.to) query.set('to', dates.to)
  return query
}
