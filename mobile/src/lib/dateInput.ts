/*
 * Paketsiz tarih girişi (K-93): kullanıcı "GG.AA.YYYY" yazar veya hızlı seçimlerden birine dokunur. İç biçim
 * ISO tarihtir ("2026-10-14"); hesaplar UTC ile yapılır ki saat dilimi yüzünden gün kaymasın.
 */

const pad = (n: number) => String(n).padStart(2, '0')

/** "14.10.2026" (veya "14/10/2026", "14-10-2026", tek haneli gün/ay) → "2026-10-14"; geçersizse null. */
export function parseTrDate(text: string): string | null {
  const match = /^\s*(\d{1,2})[./-](\d{1,2})[./-](\d{4})\s*$/.exec(text)
  if (!match) return null
  const [day, month, year] = [Number(match[1]), Number(match[2]), Number(match[3])]
  if (month < 1 || month > 12 || day < 1 || year < 1900 || year > 2100) return null
  const date = new Date(Date.UTC(year, month - 1, day))
  // 31.04 veya 29.02 (artık olmayan yıl) gibi takvimde olmayan günler: Date bir sonraki aya taşar
  if (date.getUTCMonth() !== month - 1 || date.getUTCDate() !== day) return null
  return `${year}-${pad(month)}-${pad(day)}`
}

/** "2026-10-14" → "14.10.2026" (alanda gösterim) */
export function formatTrDate(iso: string): string {
  const [year, month, day] = iso.slice(0, 10).split('-')
  return `${day}.${month}.${year}`
}

/** ISO tarihe gün ekler. */
export function addDaysIso(iso: string, days: number): string {
  const date = new Date(`${iso.slice(0, 10)}T00:00:00Z`)
  date.setUTCDate(date.getUTCDate() + days)
  return date.toISOString().slice(0, 10)
}

/** ISO tarihe ay ekler; ayın son gününü aşarsa ayın son günü (31 Ocak + 1 ay = 28/29 Şubat). */
export function addMonthsIso(iso: string, months: number): string {
  const [year, month, day] = iso.slice(0, 10).split('-').map(Number)
  const lastDay = new Date(Date.UTC(year, month - 1 + months + 1, 0)).getUTCDate()
  const date = new Date(Date.UTC(year, month - 1 + months, Math.min(day, lastDay)))
  return date.toISOString().slice(0, 10)
}

export interface QuickDate {
  label: string
  value: string
}

/** Görüşme tarihi için hızlı seçimler. */
export function pastQuickDates(today: string): QuickDate[] {
  return [
    { label: 'Bugün', value: today },
    { label: 'Dün', value: addDaysIso(today, -1) },
  ]
}

/** Sonraki görüşme tarihi için hızlı seçimler (görüşme tarihinden itibaren). */
export function futureQuickDates(from: string): QuickDate[] {
  return [
    { label: '1 hafta sonra', value: addDaysIso(from, 7) },
    { label: '2 hafta sonra', value: addDaysIso(from, 14) },
    { label: '1 ay sonra', value: addMonthsIso(from, 1) },
  ]
}
