import styles from './Logo.module.css'

/**
 * Okul (Selçuk Üniversitesi) amblemi ve sistem adı (sol menü ve giriş ekranı). Amblem public/selcuk-logo.png.
 * size="large": giriş ekranının tanıtım panelinde büyük gösterim.
 */
export function Logo({ title, subtitle, size = 'default' }: { title: string; subtitle?: string; size?: 'default' | 'large' }) {
  return (
    <div className={`${styles.logo} ${size === 'large' ? styles.large : ''}`}>
      <img className={styles.mark} src="/selcuk-logo.png" alt="" aria-hidden="true" />
      <div>
        <div className={styles.title}>{title}</div>
        {subtitle ? <div className={styles.subtitle}>{subtitle}</div> : null}
      </div>
    </div>
  )
}
