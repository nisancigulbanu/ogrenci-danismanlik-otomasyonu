import { X } from 'lucide-react'
import { useEffect, useId, useRef, type ReactNode } from 'react'
import styles from './Dialog.module.css'

/** Klavyeyle odaklanabilen öğeler (zorunlu pencerede Tab döngüsü için). */
const focusableSelector =
  'button:not([disabled]), a[href], input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])'

/**
 * Basit pencere (modal). Açılınca kapat düğmesine odaklanır, Esc ve arka plana tıklama kapatır,
 * kapanınca odağı açan öğeye geri verir (klavye kullanıcıları için).
 * dismissible=false: zorunlu bilgilendirme (Salı revizyonu, madde 3) — kapat düğmesi yok, Esc ve arka plana
 * tıklama kapatmaz; pencere yalnızca içindeki düğmeyle kapanır. Açılınca ilk düğmeye odaklanır.
 */
export function Dialog({
  title,
  onClose,
  children,
  size = 'large',
  closeOnBackdrop = true,
  dismissible = true,
}: {
  title: string
  onClose: () => void
  children: ReactNode
  /** small: onay pencereleri için dar pencere */
  size?: 'small' | 'large'
  /** Formlarda false: yanlışlıkla dışarı tıklayınca yazılanlar kaybolmasın */
  closeOnBackdrop?: boolean
  /** false: kullanıcı yalnızca pencere içindeki düğmeyle ilerleyebilir */
  dismissible?: boolean
}) {
  const titleId = useId()
  const closeRef = useRef<HTMLButtonElement>(null)
  const dialogRef = useRef<HTMLDivElement>(null)
  const dismissibleRef = useRef(dismissible)
  // onClose ref'te tutulur: üst bileşen yeniden çizildiğinde (ör. form yazılırken) etki tekrar çalışıp
  // odağı kapat düğmesine taşımasın
  const onCloseRef = useRef(onClose)
  useEffect(() => {
    onCloseRef.current = onClose
  }, [onClose])

  useEffect(() => {
    const previouslyFocused = document.activeElement as HTMLElement | null
    if (dismissibleRef.current) {
      closeRef.current?.focus()
    } else {
      dialogRef.current?.querySelector<HTMLElement>('button')?.focus()
    }
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape' && dismissibleRef.current) onCloseRef.current()
      // Zorunlu pencerede Tab odağı pencerenin içinde döndürür: klavyeyle arkadaki sayfaya geçilemez
      if (event.key === 'Tab' && !dismissibleRef.current && dialogRef.current) {
        const focusable = Array.from(dialogRef.current.querySelectorAll<HTMLElement>(focusableSelector))
        const active = document.activeElement
        const inside = dialogRef.current.contains(active)
        const edge = event.shiftKey ? focusable[0] : focusable[focusable.length - 1]
        if (focusable.length === 0 || !inside || active === edge) {
          event.preventDefault()
          ;(event.shiftKey ? focusable[focusable.length - 1] : focusable[0])?.focus()
        }
      }
    }
    document.addEventListener('keydown', onKeyDown)
    return () => {
      document.removeEventListener('keydown', onKeyDown)
      previouslyFocused?.focus()
    }
  }, [])

  return (
    <div className={styles.backdrop} onClick={closeOnBackdrop && dismissible ? onClose : undefined}>
      <div
        ref={dialogRef}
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
          {dismissible ? (
            <button ref={closeRef} type="button" className={styles.close} onClick={onClose} aria-label="Kapat">
              <X size={20} />
            </button>
          ) : null}
        </header>
        <div className={styles.body}>{children}</div>
      </div>
    </div>
  )
}
