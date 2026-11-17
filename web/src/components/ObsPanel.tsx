import { Lock } from 'lucide-react'
import type { ReactNode } from 'react'
import { formatDateTime } from '../lib/format'
import styles from './ObsPanel.module.css'

/**
 * OBİS'ten gelen salt okunur bilgilerin gri çerçevesi (tasarım kuralı: OBS verisi gri zeminde, kilit ikonlu etiketle).
 * Danışmanlık verileri bu çerçevenin dışında, beyaz kartlarda gösterilir.
 */
export function ObsPanel({ title, lastSyncedAt, children }: { title: string; lastSyncedAt?: string | null; children: ReactNode }) {
  return (
    <section className={styles.panel} aria-label={`${title} (OBS, salt okunur)`}>
      <header className={styles.header}>
        <h2 className={styles.title}>{title}</h2>
        <ObsChip lastSyncedAt={lastSyncedAt} />
      </header>
      {children}
    </section>
  )
}

export function ObsChip({ lastSyncedAt }: { lastSyncedAt?: string | null }) {
  return (
    <span className={styles.chip}>
      <Lock size={13} aria-hidden="true" />
      OBS · salt okunur{lastSyncedAt ? ` · son güncelleme ${formatDateTime(lastSyncedAt)}` : ''}
    </span>
  )
}
