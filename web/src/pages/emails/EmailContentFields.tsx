import { useRef } from 'react'
import type { EmailPlaceholder } from '../../api/types'
import { TextArea } from '../../components/TextArea'
import { TextField } from '../../components/TextField'
import { BODY_MAX, insertPlaceholder, SUBJECT_MAX } from '../../lib/emails'
import styles from './Emails.module.css'

/**
 * Konu ve metin alanları ile alan düğmeleri ({ad} …). Alan, metinde imlecin olduğu yere eklenir; gönderirken her öğrenci
 * için doldurulur. Mail yazma penceresi ve şablon formu ortak kullanır.
 */
export function EmailContentFields({
  subject,
  body,
  onSubject,
  onBody,
  placeholders,
  errors,
}: {
  subject: string
  body: string
  onSubject: (value: string) => void
  onBody: (value: string) => void
  placeholders: EmailPlaceholder[]
  errors: { subject?: string; body?: string }
}) {
  const bodyRef = useRef<HTMLTextAreaElement>(null)

  const insert = (key: string) => {
    const element = bodyRef.current
    const result = insertPlaceholder(body, key, element?.selectionStart, element?.selectionEnd)
    onBody(result.text)
    // İmleç eklenen alanın sonuna taşınır (yazmaya devam edilebilsin)
    requestAnimationFrame(() => {
      element?.focus()
      element?.setSelectionRange(result.cursor, result.cursor)
    })
  }

  return (
    <>
      <TextField label="Konu" value={subject} maxLength={SUBJECT_MAX} onChange={(e) => onSubject(e.target.value)} error={errors.subject} />
      <TextArea
        ref={bodyRef}
        label="Metin"
        rows={9}
        value={body}
        maxLength={BODY_MAX}
        onChange={(e) => onBody(e.target.value)}
        error={errors.body}
      />
      {placeholders.length > 0 ? (
        <div className={styles.placeholders}>
          <span>Alan ekle:</span>
          {placeholders.map((p) => (
            <button key={p.key} type="button" className={styles.chip} title={p.label} aria-label={`${p.label} alanını ekle`} onClick={() => insert(p.key)}>
              {`{${p.key}}`}
            </button>
          ))}
        </div>
      ) : null}
    </>
  )
}
