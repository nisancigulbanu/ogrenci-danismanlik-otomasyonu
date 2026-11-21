import { calendarBoxParts } from '../lib/format'
import styles from './DateBox.module.css'

/**
 * Takvim kutusu ("PZT 26", tasarım 4). Görsel bir özettir; tarih satırda ekran okuyucu için ayrıca yazılmalıdır.
 * warning: tarih geçti (ör. gecikmiş takip görüşmesi); turuncu, anlamı satırdaki rozet taşır.
 */
export function DateBox({ date, warning = false }: { date: string; warning?: boolean }) {
  const { weekday, day } = calendarBoxParts(date)
  return (
    <span className={`${styles.box} ${warning ? styles.warning : ''}`} aria-hidden="true">
      <span className={styles.weekday}>{weekday}</span>
      <span className={styles.day}>{day}</span>
    </span>
  )
}
