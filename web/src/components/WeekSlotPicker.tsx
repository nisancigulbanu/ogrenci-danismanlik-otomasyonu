import { ChevronLeft, ChevronRight } from 'lucide-react'
import type { AppointmentSlot, AppointmentSlots } from '../api/types'
import { addDays, formatDayLong, formatTime, weekRangeLabel } from '../lib/appointments'
import { calendarBoxParts } from '../lib/format'
import styles from './WeekSlotPicker.module.css'

export interface SelectedSlot {
  date: string
  startTime: string
  endTime: string
}

interface WeekSlotPickerProps {
  data: Pick<AppointmentSlots, 'weekStart' | 'firstWeekStart' | 'lastWeekStart' | 'slotMinutes' | 'slots'>
  selected: SelectedSlot | null
  onSelect: (slot: SelectedSlot) => void
  onWeekChange: (weekStart: string) => void
  /** Hafta yüklenirken düğmeler pasif kalır. */
  busy?: boolean
}

const sameSlot = (a: SelectedSlot | null, b: AppointmentSlot) => a !== null && a.date === b.date && a.startTime === b.startTime

/**
 * Haftalık randevu dilimi seçici (tasarım 13: "1. Saat seçin"). Pazartesi–cuma sütunları, müsait / seçili / dolu dilimler.
 * Dolu ve geçmiş dilimler pasiftir. Randevu alınmış (dolu) dilim saati geçmiş olsa da üstü çizili gösterilir; yalnızca saati
 * geçmiş boş dilim soluk görünür. Durum yalnızca renkle değil, üstü çizili yazı ve ekran okuyucu metniyle de belirtilir.
 * Dilimlerin durumunu sunucu hesaplar.
 */
export function WeekSlotPicker({ data, selected, onSelect, onWeekChange, busy }: WeekSlotPickerProps) {
  const days = [0, 1, 2, 3, 4].map((offset) => addDays(data.weekStart, offset))
  const canGoBack = data.weekStart > data.firstWeekStart
  const canGoForward = data.weekStart < data.lastWeekStart

  return (
    <div className={styles.picker}>
      <div className={styles.weekNav}>
        <button
          type="button"
          className={styles.navButton}
          onClick={() => onWeekChange(addDays(data.weekStart, -7))}
          disabled={!canGoBack || busy}
          aria-label="Önceki hafta"
        >
          <ChevronLeft size={18} aria-hidden="true" />
        </button>
        <span className={styles.weekLabel} aria-live="polite">
          {weekRangeLabel(data.weekStart)}
        </span>
        <button
          type="button"
          className={styles.navButton}
          onClick={() => onWeekChange(addDays(data.weekStart, 7))}
          disabled={!canGoForward || busy}
          aria-label="Sonraki hafta"
        >
          <ChevronRight size={18} aria-hidden="true" />
        </button>
      </div>

      <div className={styles.grid}>
        {days.map((day) => {
          const { weekday, day: dayNumber } = calendarBoxParts(day)
          const slots = data.slots.filter((s) => s.date === day)
          return (
            <div key={day} className={styles.column} role="group" aria-label={formatDayLong(day)}>
              <div className={styles.dayHeader} aria-hidden="true">
                <span className={styles.weekday}>{weekday}</span>
                <span className={styles.dayNumber}>{dayNumber}</span>
              </div>
              {slots.length === 0 ? <span className={styles.noSlots}>—</span> : null}
              {slots.map((slot) => {
                const isSelected = sameSlot(selected, slot)
                const unavailable = slot.state !== 'Available'
                const stateClass = slot.state === 'Taken' ? styles.taken : slot.state === 'Past' ? styles.past : ''
                return (
                  <button
                    key={slot.startTime}
                    type="button"
                    className={`${styles.slot} ${isSelected ? styles.selected : ''} ${stateClass}`}
                    disabled={unavailable || busy}
                    aria-pressed={isSelected}
                    onClick={() => onSelect({ date: slot.date, startTime: slot.startTime, endTime: slot.endTime })}
                  >
                    {formatTime(slot.startTime)}
                    {unavailable ? <span className="visually-hidden">{slot.state === 'Taken' ? ' (dolu)' : ' (geçti)'}</span> : null}
                  </button>
                )
              })}
            </div>
          )
        })}
      </div>

      <div className={styles.legend}>
        <span className={styles.legendItem}>
          <span className={`${styles.swatch} ${styles.swatchAvailable}`} aria-hidden="true" />
          Müsait
        </span>
        <span className={styles.legendItem}>
          <span className={`${styles.swatch} ${styles.swatchSelected}`} aria-hidden="true" />
          Seçili
        </span>
        <span className={styles.legendItem}>
          <span className={`${styles.swatch} ${styles.swatchTaken}`} aria-hidden="true" />
          Dolu
        </span>
        <span className={styles.legendItem}>
          <span className={`${styles.swatch} ${styles.swatchPast}`} aria-hidden="true" />
          Geçti
        </span>
        <span>Görüşmeler {data.slotMinutes} dakikadır</span>
      </div>
    </div>
  )
}
