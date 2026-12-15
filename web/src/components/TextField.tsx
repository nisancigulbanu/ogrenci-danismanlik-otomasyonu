import { Eye, EyeOff } from 'lucide-react'
import { useId, useState, type InputHTMLAttributes } from 'react'
import styles from './TextField.module.css'

interface TextFieldProps extends InputHTMLAttributes<HTMLInputElement> {
  label: string
  error?: string
  hint?: string
  /** Şifre alanında "Şifreyi göster" düğmesi; basılınca alan düz metne döner. */
  revealable?: boolean
  /**
   * Alanın sağında sabit ek (ör. giriş ekranındaki "@ogr.selcuk.edu.tr"); ekran okuyucuya da okunur.
   * Boş metin: ek geçici olarak gizlenir ama yerleşim aynı kalır (yazarken alan yeniden oluşturulup odak kaybolmasın).
   */
  suffix?: string
}

/** Etiket üstte, 44px yükseklikte alan. Hata ve ipucu metni alanla ilişkilendirilir (ekran okuyucular için). */
export function TextField({ label, error, hint, id, revealable, suffix, type, ...rest }: TextFieldProps) {
  const generatedId = useId()
  const inputId = id ?? generatedId
  const message = error ? `${inputId}-error` : hint ? `${inputId}-hint` : undefined
  const describedBy = [suffix ? `${inputId}-suffix` : undefined, message].filter(Boolean).join(' ') || undefined
  const [revealed, setRevealed] = useState(false)

  const input = (
    <input
      id={inputId}
      type={revealable && revealed ? 'text' : type}
      className={`${styles.input} ${revealable ? styles.inputWithButton : ''} ${suffix ? styles.inputWithSuffix : ''} ${error ? styles.invalid : ''}`}
      aria-invalid={error ? true : undefined}
      aria-describedby={describedBy}
      {...rest}
    />
  )

  return (
    <div className={styles.field}>
      <label htmlFor={inputId} className={styles.label}>
        {label}
      </label>
      {revealable ? (
        <div className={styles.inputWrap}>
          {input}
          {/* Etiket sabit, durum aria-pressed ile bildirilir (ekran okuyucu "basılı" / "basılı değil" der) */}
          <button
            type="button"
            className={styles.revealButton}
            aria-label="Şifreyi göster"
            aria-pressed={revealed}
            aria-controls={inputId}
            title={revealed ? 'Şifreyi gizle' : 'Şifreyi göster'}
            onClick={() => setRevealed((v) => !v)}
          >
            {revealed ? <EyeOff size={18} aria-hidden="true" /> : <Eye size={18} aria-hidden="true" />}
          </button>
        </div>
      ) : suffix !== undefined ? (
        <div className={styles.suffixGroup}>
          {input}
          {suffix ? (
            <span id={`${inputId}-suffix`} className={styles.suffix}>
              {suffix}
            </span>
          ) : null}
        </div>
      ) : (
        input
      )}
      {error ? (
        <p id={`${inputId}-error`} className={styles.error}>
          {error}
        </p>
      ) : hint ? (
        <p id={`${inputId}-hint`} className={styles.hint}>
          {hint}
        </p>
      ) : null}
    </div>
  )
}
