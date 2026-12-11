import { useId, type Ref, type TextareaHTMLAttributes } from 'react'
import styles from './TextField.module.css'

interface TextAreaProps extends TextareaHTMLAttributes<HTMLTextAreaElement> {
  label: string
  error?: string
  hint?: string
  /** İmleç konumu gerekirse (ör. mail metnine alan ekleme) */
  ref?: Ref<HTMLTextAreaElement>
}

/** Çok satırlı metin alanı; görünüm ve erişilebilirlik TextField ile aynıdır. maxLength varsa kalan karakter gösterilir. */
export function TextArea({ label, error, hint, id, maxLength, value, ref, ...rest }: TextAreaProps) {
  const generatedId = useId()
  const inputId = id ?? generatedId
  const describedBy = error ? `${inputId}-error` : hint ? `${inputId}-hint` : undefined
  const length = typeof value === 'string' ? value.length : 0

  return (
    <div className={styles.field}>
      <label htmlFor={inputId} className={styles.label}>
        {label}
      </label>
      <textarea
        ref={ref}
        id={inputId}
        className={`${styles.input} ${styles.textarea} ${error ? styles.invalid : ''}`}
        aria-invalid={error ? true : undefined}
        aria-describedby={describedBy}
        maxLength={maxLength}
        value={value}
        {...rest}
      />
      <div className={styles.footer}>
        {error ? (
          <p id={`${inputId}-error`} className={styles.error}>
            {error}
          </p>
        ) : hint ? (
          <p id={`${inputId}-hint`} className={styles.hint}>
            {hint}
          </p>
        ) : (
          <span />
        )}
        {maxLength && length > maxLength * 0.8 ? (
          <span className={styles.hint}>
            {length} / {maxLength}
          </span>
        ) : null}
      </div>
    </div>
  )
}
