import { X } from 'lucide-react'
import { useEffect, useId, useRef, type ReactNode } from 'react'
import styles from './Dialog.module.css'

/**
 * Basit pencere (modal). Açılınca kapat düğmesine odaklanır, Esc ve arka plana tıklama kapatır,
 * kapanınca odağı açan öğeye geri verir (klavye kullanıcıları için).
 */
export function Dialog({
  title,
  onClose,
  children,
  size = 'large',
  closeOnBackdrop = true,
}: {
  title: string
  onClose: () => void
  children: ReactNode
  /** small: onay pencereleri için dar pencere */
  size?: 'small' | 'large'
  /** Formlarda false: yanlışlıkla dışarı tıklayınca yazılanlar kaybolmasın */
  closeOnBackdrop?: boolean
}) {
  const titleId = useId()
  const closeRef = useRef<HTMLButtonElement>(null)
  // onClose ref'te tutulur: üst bileşen yeniden çizildiğinde (ör. form yazılırken) etki tekrar çalışıp
  // odağı kapat düğmesine taşımasın
  const onCloseRef = useRef(onClose)
  useEffect(() => {
    onCloseRef.current = onClose
  }, [onClose])

  useEffect(() => {
    const previouslyFocused = document.activeElement as HTMLElement | null
    closeRef.current?.focus()
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') onCloseRef.current()
    }
    document.addEventListener('keydown', onKeyDown)
    return () => {
      document.removeEventListener('keydown', onKeyDown)
      previouslyFocused?.focus()
    }
  }, [])

  return (
    <div className={styles.backdrop} onClick={closeOnBackdrop ? onClose : undefined}>
      <div
        className={`${styles.dialog} ${size === 'small' ? styles.small : ''}`}
        role="dialog"
        aria-modal="true"
        aria-labelledby={titleId}
        onClick={(event) => event.stopPropagation()}
      >
        <header className={styles.header}>
          <h2 id={titleId} className={styles.title}>
            {title}
          </h2>
          <button ref={closeRef} type="button" className={styles.close} onClick={onClose} aria-label="Kapat">
            <X size={20} />
          </button>
        </header>
        <div className={styles.body}>{children}</div>
      </div>
    </div>
  )
}
