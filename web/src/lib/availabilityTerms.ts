import type { AvailabilityTerm } from '../api/appointments'
import type { AvailabilityTermOption } from '../api/types'

/** Dönem seçicinin değeri: "2026-2027|Fall". */
export function termValue(term: AvailabilityTerm): string {
  return `${term.academicYear}|${term.season}`
}

/** termValue'nun tersi; seçenekler arasında yoksa undefined. */
export function termFromValue(value: string, options: readonly AvailabilityTermOption[]): AvailabilityTerm | undefined {
  const option = options.find((o) => termValue(o) === value)
  return option ? { academicYear: option.academicYear, season: option.season } : undefined
}

/**
 * Dönem seçicide görünen ad: "2026–2027 Güz (bu dönem)", "2026–2027 Bahar (sonraki dönem)",
 * "2025–2026 Bahar (salt okunur)". editable=false (bölüm başkanı) ise salt okunur notu eklenmez.
 */
export function termOptionLabel(option: AvailabilityTermOption, options: readonly AvailabilityTermOption[], editable = true): string {
  if (option.isCurrent) return `${option.label} (bu dönem)`
  const currentIndex = options.findIndex((o) => o.isCurrent)
  const isNext = currentIndex > 0 && options[currentIndex - 1] === option
  if (isNext) return `${option.label} (sonraki dönem)`
  return editable && !option.isEditable ? `${option.label} (salt okunur)` : option.label
}

/** Haftalık toplam: "1 sa 20 dk", "45 dk", "3 sa". */
export function formatMinutes(minutes: number): string {
  const hours = Math.floor(minutes / 60)
  const rest = minutes % 60
  if (hours === 0) return `${rest} dk`
  return rest === 0 ? `${hours} sa` : `${hours} sa ${rest} dk`
}
