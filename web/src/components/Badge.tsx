import type { ReactNode } from 'react'
import styles from './Badge.module.css'

/** Rozet. Turuncu = dikkat, yeşil = olumlu, gri = nötr, mavi = bilgi. Anlam her zaman metinde de yer alır. */
export function Badge({ tone = 'neutral', children }: { tone?: 'warning' | 'success' | 'neutral' | 'info'; children: ReactNode }) {
  return <span className={`${styles.badge} ${styles[tone]}`}>{children}</span>
}
