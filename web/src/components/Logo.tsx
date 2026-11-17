import styles from './Logo.module.css'

/** "ÖD" logolu sistem adı (sol menü ve giriş ekranı). */
export function Logo({ title, subtitle }: { title: string; subtitle?: string }) {
  return (
    <div className={styles.logo}>
      <span className={styles.mark} aria-hidden="true">
        ÖD
      </span>
      <div>
        <div className={styles.title}>{title}</div>
        {subtitle ? <div className={styles.subtitle}>{subtitle}</div> : null}
      </div>
    </div>
  )
}
