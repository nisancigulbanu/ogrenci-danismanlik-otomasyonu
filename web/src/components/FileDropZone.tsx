import { Upload } from 'lucide-react'
import { useId, useRef, useState, type DragEvent } from 'react'
import styles from './FileDropZone.module.css'

/**
 * Dosya seçme alanı (tasarım 14): sürükle-bırak veya "bilgisayarınızdan seçin" düğmesi.
 * Gerçek dosya girişi görsel olarak gizlidir ama klavye ve ekran okuyucu düğme üzerinden kullanır.
 */
export function FileDropZone({
  accept,
  hint,
  disabled,
  onFile,
}: {
  accept: string
  hint: string
  disabled?: boolean
  onFile: (file: File) => void
}) {
  const inputRef = useRef<HTMLInputElement>(null)
  const hintId = useId()
  const [dragging, setDragging] = useState(false)

  const onDrop = (event: DragEvent) => {
    event.preventDefault()
    setDragging(false)
    const file = event.dataTransfer.files[0]
    if (file && !disabled) onFile(file)
  }

  return (
    <div
      className={`${styles.zone} ${dragging ? styles.dragging : ''} ${disabled ? styles.disabled : ''}`}
      onDragOver={(event) => {
        event.preventDefault()
        if (!disabled) setDragging(true)
      }}
      onDragLeave={() => setDragging(false)}
      onDrop={onDrop}
    >
      <span className={styles.icon} aria-hidden="true">
        <Upload size={24} />
      </span>
      <p className={styles.text}>
        Dosyayı buraya sürükleyin ya da{' '}
        <button type="button" className={styles.pick} onClick={() => inputRef.current?.click()} disabled={disabled} aria-describedby={hintId}>
          bilgisayarınızdan seçin
        </button>
      </p>
      <p id={hintId} className={styles.hint}>
        {hint}
      </p>
      <input
        ref={inputRef}
        type="file"
        accept={accept}
        className="visually-hidden"
        tabIndex={-1}
        aria-label="Dosya seç"
        disabled={disabled}
        onChange={(event) => {
          const file = event.target.files?.[0]
          if (file) onFile(file)
          event.target.value = ''
        }}
      />
    </div>
  )
}
