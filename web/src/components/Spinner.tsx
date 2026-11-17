import styles from './Spinner.module.css'

export function Spinner({ label = 'Yükleniyor', fullPage }: { label?: string; fullPage?: boolean }) {
  return (
    <div className={fullPage ? styles.fullPage : styles.inline} role="status">
      <span className={styles.spinner} aria-hidden="true" />
      <span className="visually-hidden">{label}</span>
    </div>
  )
}
