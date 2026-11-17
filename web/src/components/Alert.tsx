import { AlertTriangle, Info } from 'lucide-react'
import type { ReactNode } from 'react'
import styles from './Alert.module.css'

/** Uyarı kutusu. Turuncu = hata/dikkat (tasarım kuralı: kırmızı kullanılmaz), mavi = bilgi. */
export function Alert({ variant = 'warning', children }: { variant?: 'warning' | 'info'; children: ReactNode }) {
  const Icon = variant === 'warning' ? AlertTriangle : Info
  return (
    <div className={`${styles.alert} ${styles[variant]}`} role={variant === 'warning' ? 'alert' : 'status'}>
      <Icon size={18} aria-hidden="true" className={styles.icon} />
      <div>{children}</div>
    </div>
  )
}
