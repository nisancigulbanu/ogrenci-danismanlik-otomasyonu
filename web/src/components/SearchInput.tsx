import { Search } from 'lucide-react'
import { useId, type InputHTMLAttributes } from 'react'
import fieldStyles from './TextField.module.css'
import styles from './SearchInput.module.css'

/** Büyüteç ikonlu arama kutusu. */
export function SearchInput({ label, id, ...rest }: InputHTMLAttributes<HTMLInputElement> & { label: string }) {
  const generatedId = useId()
  const inputId = id ?? generatedId
  return (
    <div className={fieldStyles.field}>
      <label htmlFor={inputId} className={fieldStyles.label}>
        {label}
      </label>
      <div className={styles.wrapper}>
        <Search size={18} className={styles.icon} aria-hidden="true" />
        <input id={inputId} type="search" className={`${fieldStyles.input} ${styles.input}`} {...rest} />
      </div>
    </div>
  )
}
