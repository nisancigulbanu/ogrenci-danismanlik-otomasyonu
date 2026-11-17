import type { ReactNode } from 'react'
import styles from './PageHeader.module.css'

/** Sayfa başlığı + tek satırlık özet + sağda sayfa düzeyi aksiyon. */
export function PageHeader({ title, description, actions }: { title: string; description?: string; actions?: ReactNode }) {
  return (
    <header className={styles.header}>
      <div>
        <h1 className={styles.title}>{title}</h1>
        {description ? <p className={styles.description}>{description}</p> : null}
      </div>
      {actions ? <div>{actions}</div> : null}
    </header>
  )
}
