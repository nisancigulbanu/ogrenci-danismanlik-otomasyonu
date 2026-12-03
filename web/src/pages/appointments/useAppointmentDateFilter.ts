import { useState } from 'react'
import { appointmentDateRange, type AppointmentDatePreset } from '../../lib/appointments'
import { todayIsoDate } from '../../lib/format'

export type AppointmentDateFilterState = ReturnType<typeof useAppointmentDateFilter>

/**
 * Randevu listelerinin tarih filtresi (Tümü / Son 7 gün / Son 30 gün / Tarih aralığı). Süzme sunucuda yapılır
 * (from / to); onChange ile liste ilk sayfaya döndürülür. Ters aralıkta rangeError dolar ve istek atılmamalıdır.
 */
export function useAppointmentDateFilter(onChange: () => void) {
  const [preset, setPresetState] = useState<AppointmentDatePreset>('all')
  const [custom, setCustomState] = useState({ from: '', to: '' })
  const range = appointmentDateRange(preset, custom, todayIsoDate())
  const rangeError = range.from && range.to && range.from > range.to ? 'Bitiş tarihi başlangıç tarihinden önce olamaz.' : undefined

  return {
    preset,
    custom,
    range,
    rangeError,
    /** Tümü dışında bir seçenek seçili mi (boş liste metni için) */
    filtered: preset !== 'all',
    /** Sorgu anahtarına eklenecek değerler */
    queryKey: [range.from ?? null, range.to ?? null] as const,
    setPreset: (value: AppointmentDatePreset) => {
      setPresetState(value)
      onChange()
    },
    setCustom: (key: 'from' | 'to', value: string) => {
      setCustomState((current) => ({ ...current, [key]: value }))
      onChange()
    },
  }
}
