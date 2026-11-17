import styles from './Avatar.module.css'
import { initialsOf } from './initials'

export function Avatar({ name, size = 40, tone = 'light' }: { name: string; size?: number; tone?: 'light' | 'dark' }) {
  return (
    <span className={`${styles.avatar} ${styles[tone]}`} style={{ width: size, height: size }} aria-hidden="true">
      {initialsOf(name)}
    </span>
  )
}
