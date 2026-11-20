import type { TermResult } from '../api/types'
import { formatGpa, isGpaBelow } from '../lib/format'
import styles from './TermGpaChart.module.css'

const MAX_GPA = 4

/** Dönem ortalamaları: 0–4.00 ölçekli yatay çubuklar; bölüm eşiğinin altı turuncu (tasarım: öğrenci detay). */
export function TermGpaChart({ results, threshold }: { results: TermResult[]; threshold: number }) {
  if (results.length === 0) {
    return <p className={styles.empty}>Henüz tamamlanmış dönem yok.</p>
  }
  return (
    <figure className={styles.figure}>
      <ul className={styles.list}>
        {results.map((result) => {
          const atRisk = isGpaBelow(result.termGpa, threshold)
          return (
            <li key={`${result.academicYear}-${result.season}`} className={styles.row}>
              <span className={styles.label}>{result.label}</span>
              <span className={styles.track} aria-hidden="true">
                <span
                  className={`${styles.bar} ${atRisk ? styles.barWarning : ''}`}
                  style={{ width: `${(Math.min(result.termGpa, MAX_GPA) / MAX_GPA) * 100}%` }}
                />
              </span>
              <span className={styles.value}>
                {formatGpa(result.termGpa)}
                {atRisk ? <span className="visually-hidden"> ({threshold.toFixed(2)} altı)</span> : null}
              </span>
            </li>
          )
        })}
      </ul>
      <figcaption className={styles.caption}>Çubuk ölçeği 0–4.00 · {threshold.toFixed(2)} altı turuncu</figcaption>
    </figure>
  )
}
