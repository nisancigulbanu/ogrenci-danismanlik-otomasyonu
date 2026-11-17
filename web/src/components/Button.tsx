import type { ButtonHTMLAttributes } from 'react'
import styles from './Button.module.css'

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: 'primary' | 'secondary'
  fullWidth?: boolean
  loading?: boolean
}

/** Birincil: lacivert dolgu; ikincil: beyaz zemin + ince kenarlık (tasarımdaki "Onayla" / "Başka saat öner"). */
export function Button({ variant = 'primary', fullWidth, loading, disabled, children, className, ...rest }: ButtonProps) {
  const classes = [styles.button, styles[variant], fullWidth ? styles.fullWidth : '', className ?? ''].join(' ')
  return (
    <button className={classes} disabled={disabled || loading} aria-busy={loading || undefined} {...rest}>
      {loading ? 'Lütfen bekleyin…' : children}
    </button>
  )
}
