import { useId } from 'react'
import styles from './YesNoField.module.css'

interface YesNoFieldProps {
  label: string
  /** 'true' | 'false' | '' (henüz cevaplanmadı) */
  value: string
  onChange: (value: 'true' | 'false') => void
  error?: string
  name?: string
}

/**
 * Evet/Hayır sorusu (radyo düğmeleri). Varsayılan cevap yoktur: zorunlu sorularda öğrencinin açıkça seçmesi beklenir,
 * yanlışlıkla "Hayır" kalmış bir sağlık veya öncelikli grup sorusu burs değerlendirmesini etkilerdi.
 */
export function YesNoField({ label, value, onChange, error, name }: YesNoFieldProps) {
  const id = useId()
  const groupName = name ?? id
  return (
    <fieldset className={styles.field} aria-invalid={error ? true : undefined} aria-describedby={error ? `${id}-error` : undefined}>
      <legend className={styles.legend}>{label}</legend>
      <div className={styles.options}>
        {(['true', 'false'] as const).map((option) => (
          <label key={option} className={styles.option}>
            <input type="radio" name={groupName} value={option} checked={value === option} onChange={() => onChange(option)} />
            <span>{option === 'true' ? 'Evet' : 'Hayır'}</span>
          </label>
        ))}
      </div>
      {error ? (
        <p id={`${id}-error`} className={styles.error}>
          {error}
        </p>
      ) : null}
    </fieldset>
  )
}
