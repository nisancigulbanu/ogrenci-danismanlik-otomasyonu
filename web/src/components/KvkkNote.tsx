import { ShieldCheck } from 'lucide-react'
import type { ReactNode } from 'react'
import { Link } from 'react-router'
import styles from './KvkkNote.module.css'

/** Kişisel veri işlenen yerlerde kısa KVKK notu ve "KVKK ve gizlilik" bağlantısı (9.3). */
export function KvkkNote({ children }: { children: ReactNode }) {
  return (
    <p className={styles.note}>
      <ShieldCheck size={16} aria-hidden="true" className={styles.icon} />
      <span>
        {children} <Link to="/kvkk-ve-gizlilik">KVKK ve gizlilik</Link>
      </span>
    </p>
  )
}
