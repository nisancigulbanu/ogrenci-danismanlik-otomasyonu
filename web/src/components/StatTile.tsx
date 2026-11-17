import type { ReactNode } from 'react'
import styles from './StatTile.module.css'

/** Özet kutusu: küçük etiket + büyük değer (tasarım: GANO / Son dönem / AKTS / Bu dönem). */
export function StatTile({ label, value, suffix, warning, warningText }: {
  label: string
  value: ReactNode
  suffix?: string
  warning?: boolean
  /** Renk tek başına anlam taşımasın diye ekran okuyucuya okunan açıklama. */
  warningText?: string
}) {
  return (
    <div className={`${styles.tile} ${warning ? styles.warning : ''}`}>
      <div className={styles.label}>{label}</div>
      <div className={styles.value}>
        {value}
        {suffix ? <span className={styles.suffix}> {suffix}</span> : null}
        {warning && warningText ? <span className="visually-hidden"> ({warningText})</span> : null}
      </div>
    </div>
  )
}
