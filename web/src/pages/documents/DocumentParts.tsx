import { Download, Eye } from 'lucide-react'
import { useState, type FormEvent } from 'react'
import { documentsApi } from '../../api/documents'
import type { DocumentItem } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Button } from '../../components/Button'
import { Dialog } from '../../components/Dialog'
import { TextArea } from '../../components/TextArea'
import { documentBadge, fileKindLabel, openInNewTab, saveBlob } from '../../lib/documents'
import { errorText } from '../appointments/useAppointmentMutation'
import styles from './Documents.module.css'
import { useDocumentMutation } from './useDocumentMutation'

const NOTE_MAX = 500

/** Durum rozeti + (varsa) danışman notu ve düzeltme bağı. */
export function DocumentStatusCell({ item }: { item: DocumentItem }) {
  const badge = documentBadge(item)
  return (
    <>
      <Badge tone={badge.tone}>{badge.label}</Badge>
      {item.reviewNote ? <div className={styles.cellNote}>Danışman notu: {item.reviewNote}</div> : null}
    </>
  )
}

/** "PDF" rozeti + dosya adı + (düzeltilmiş sürümse) önceki belge. */
export function DocumentFileName({ item }: { item: DocumentItem }) {
  return (
    <div className={styles.fileCell}>
      <span className={styles.kind} aria-hidden="true">
        {fileKindLabel(item.fileName)}
      </span>
      <div className={styles.fileText}>
        <span className={styles.fileName}>{item.fileName}</span>
        {item.replacesFileName ? <span className={styles.cellNote}>Düzeltilmiş sürüm · önceki: {item.replacesFileName}</span> : null}
        {item.description && item.type !== 'Other' ? <span className={styles.cellNote}>{item.description}</span> : null}
      </div>
    </div>
  )
}

/** İndir / Görüntüle: dosya yetkili istekle alınır (access token bellekte olduğu için düz bağlantı kullanılamaz). */
export function DocumentFileButtons({ item, showView }: { item: DocumentItem; showView?: boolean }) {
  const [error, setError] = useState<string>()
  const [busy, setBusy] = useState(false)

  const run = async (action: () => Promise<void>) => {
    setError(undefined)
    setBusy(true)
    try {
      await action()
    } catch (e) {
      setError(errorText(e, 'Dosya açılamadı.'))
    } finally {
      setBusy(false)
    }
  }

  return (
    <>
      {showView ? (
        <button
          type="button"
          className={styles.linkButton}
          disabled={busy}
          onClick={() => run(() => openInNewTab(() => documentsApi.file(item.id, true), item.fileName))}
          aria-label={`${item.fileName} dosyasını görüntüle`}
        >
          <Eye size={16} aria-hidden="true" /> Görüntüle
        </button>
      ) : null}
      <button
        type="button"
        className={styles.linkButton}
        disabled={busy}
        onClick={() => run(async () => saveBlob(await documentsApi.file(item.id), item.fileName))}
        aria-label={`${item.fileName} dosyasını indir`}
      >
        <Download size={16} aria-hidden="true" /> İndir
      </button>
      {error ? (
        <span className={styles.inlineError} role="alert">
          {error}
        </span>
      ) : null}
    </>
  )
}

/** Danışmanın "Düzeltme iste" penceresi: öğrenciye neyin düzeltileceği yazılmalıdır. */
export function CorrectionDialog({ item, onClose }: { item: DocumentItem; onClose: () => void }) {
  const [note, setNote] = useState('')
  const [error, setError] = useState<string>()
  const mutation = useDocumentMutation((text: string) => documentsApi.review(item.id, 'CorrectionRequested', text), onClose)

  const submit = (event: FormEvent) => {
    event.preventDefault()
    if (!note.trim()) {
      setError('Öğrenciye neyin düzeltilmesi gerektiğini yazın.')
      return
    }
    mutation.mutate(note.trim())
  }

  return (
    <Dialog title="Düzeltme iste" onClose={onClose} size="small" closeOnBackdrop={false}>
      <form className={styles.dialogForm} onSubmit={submit} noValidate>
        {mutation.isError ? <Alert>{errorText(mutation.error, 'İşlem yapılamadı. Lütfen tekrar deneyin.')}</Alert> : null}
        <p>
          {item.studentFirstName} {item.studentLastName} · {item.fileName}. Öğrenci düzeltilmiş sürümü bu belgeye bağlı olarak gönderir.
        </p>
        <TextArea
          label="Öğrenciye açıklama"
          rows={3}
          maxLength={NOTE_MAX}
          required
          value={note}
          onChange={(e) => {
            setNote(e.target.value)
            setError(undefined)
          }}
          error={error}
        />
        <div className={styles.dialogActions}>
          <Button type="button" variant="secondary" onClick={onClose}>
            Vazgeç
          </Button>
          <Button type="submit" loading={mutation.isPending}>
            Düzeltme iste
          </Button>
        </div>
      </form>
    </Dialog>
  )
}

/** Danışmanın inceleme düğmeleri (yalnızca sunucu canReview dediğinde). */
export function ReviewButtons({ item, onRequestCorrection }: { item: DocumentItem; onRequestCorrection: () => void }) {
  const reviewed = useDocumentMutation(() => documentsApi.review(item.id, 'Reviewed', null))
  if (!item.canReview) return null
  return (
    <>
      <Button className={styles.smallButton} loading={reviewed.isPending} onClick={() => reviewed.mutate(undefined)}>
        İncelendi
      </Button>
      <Button variant="secondary" className={styles.smallButton} onClick={onRequestCorrection}>
        Düzeltme iste
      </Button>
      {reviewed.isError ? (
        <span className={styles.inlineError} role="alert">
          {errorText(reviewed.error, 'İşaretlenemedi.')}
        </span>
      ) : null}
    </>
  )
}
