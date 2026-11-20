import { useQuery } from '@tanstack/react-query'
import { X } from 'lucide-react'
import { useRef, useState, type FormEvent } from 'react'
import { UploadAbortedError } from '../../api/client'
import { documentsApi } from '../../api/documents'
import type { DocumentItem, DocumentType } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { Dialog } from '../../components/Dialog'
import { FileDropZone } from '../../components/FileDropZone'
import { PageHeader } from '../../components/PageHeader'
import { Pagination } from '../../components/Pagination'
import { Select } from '../../components/Select'
import { Spinner } from '../../components/Spinner'
import tableStyles from '../../components/Table.module.css'
import { TextField } from '../../components/TextField'
import {
  ACCEPT_ATTRIBUTE,
  checkFile,
  DESCRIPTION_MAX,
  documentTypeLabels,
  fileKindLabel,
  formatFileSize,
} from '../../lib/documents'
import { formatLocalDate } from '../../lib/format'
import { errorText } from '../appointments/useAppointmentMutation'
import { DocumentFileButtons, DocumentFileName, DocumentStatusCell } from './DocumentParts'
import styles from './Documents.module.css'
import { useDocumentMutation } from './useDocumentMutation'

const PAGE_SIZE = 10
const typeOptions = (Object.keys(documentTypeLabels) as DocumentType[]).map((t) => ({ value: t, label: documentTypeLabels[t] }))

/**
 * Öğrencinin belge ekranı (tasarım: "14 · Belge yükleme (öğrenci).png", rapor Senaryo 4).
 * Dosya türü ve boyutu burada ön kontrol edilir; asıl denetim (dosya imzası dahil) sunucudadır.
 */
export function StudentDocumentsPage() {
  const [page, setPage] = useState(1)
  const [replacing, setReplacing] = useState<DocumentItem | null>(null)
  const query = useQuery({ queryKey: ['documents', 'All', page], queryFn: () => documentsApi.list('All', page, PAGE_SIZE) })

  return (
    <>
      <PageHeader title="Belgelerim" description="Dilekçe, staj ve muafiyet belgelerinizi danışmanınıza buradan iletin." />
      {query.isError ? (
        <Alert>{errorText(query.error, 'Belgeler yüklenemedi.')}</Alert>
      ) : query.isPending ? (
        <Spinner label="Belgeler yükleniyor" />
      ) : (
        <>
          <UploadCard
            key={replacing?.id ?? 'new'}
            canUpload={query.data.canUpload}
            maxPending={query.data.maxPending}
            replacing={replacing}
            onDone={() => setReplacing(null)}
          />
          <MyDocuments
            documents={query.data.items}
            totalCount={query.data.totalCount}
            page={page}
            onPageChange={setPage}
            onReplace={(item) => {
              setReplacing(item)
              window.scrollTo({ top: 0, behavior: 'smooth' })
            }}
          />
        </>
      )}
    </>
  )
}

function UploadCard({
  canUpload,
  maxPending,
  replacing,
  onDone,
}: {
  canUpload: boolean
  maxPending: number
  replacing: DocumentItem | null
  onDone: () => void
}) {
  const [type, setType] = useState<DocumentType>(replacing?.type ?? 'Internship')
  const [description, setDescription] = useState('')
  const [file, setFile] = useState<File | null>(null)
  const [progress, setProgress] = useState(0)
  const [errors, setErrors] = useState<{ file?: string; description?: string }>({})
  const [sent, setSent] = useState(false)
  const abortRef = useRef<AbortController | null>(null)

  const upload = useDocumentMutation(
    (selected: File) => {
      abortRef.current = new AbortController()
      return documentsApi.upload(
        { file: selected, type, description: description.trim() || null, replacesDocumentId: replacing?.id ?? null },
        { onProgress: setProgress, signal: abortRef.current.signal },
      )
    },
    () => {
      setFile(null)
      setDescription('')
      setProgress(0)
      setSent(true)
      onDone()
    },
  )

  const chooseFile = (selected: File) => {
    setSent(false)
    upload.reset()
    setProgress(0)
    const error = checkFile(selected)
    setErrors((e) => ({ ...e, file: error ?? undefined }))
    setFile(error ? null : selected)
  }

  const submit = (event: FormEvent) => {
    event.preventDefault()
    const next: typeof errors = {}
    if (!file) next.file = 'Göndermek için bir dosya seçin.'
    if (type === 'Other' && !description.trim()) next.description = '"Diğer" türü için belgenin ne olduğunu yazın.'
    setErrors(next)
    if (next.file || next.description || !file) return
    setSent(false)
    upload.mutate(file)
  }

  const cancelOrRemove = () => {
    if (upload.isPending) {
      abortRef.current?.abort()
    }
    setFile(null)
    setProgress(0)
    upload.reset()
  }

  const uploadError = upload.isError && !(upload.error instanceof UploadAbortedError) ? upload.error : null
  const isOther = type === 'Other'

  return (
    <Card title={replacing ? 'Düzeltilmiş sürümü yükle' : 'Yeni belge yükle'} className={styles.uploadCard}>
      <form className={styles.uploadForm} onSubmit={submit} noValidate>
        {replacing ? (
          <Alert variant="info">
            "{replacing.fileName}" belgesinin düzeltilmiş sürümünü gönderiyorsunuz.
            {replacing.reviewNote ? ` Danışman notu: ${replacing.reviewNote}` : ''}
          </Alert>
        ) : null}
        {!canUpload ? (
          <Alert variant="info">
            İncelenmeyi bekleyen en fazla {maxPending} belgeniz olabilir. Danışmanınızın incelemesini bekleyin veya bekleyen bir
            belgeyi geri çekin.
          </Alert>
        ) : null}
        {uploadError ? <Alert>{errorText(uploadError, 'Belge gönderilemedi. Lütfen tekrar deneyin.')}</Alert> : null}
        {sent ? <Alert variant="info">Belgeniz danışmanınıza iletildi. Durumunu aşağıdaki listeden izleyebilirsiniz.</Alert> : null}

        <div className={styles.formRow}>
          <Select
            label="Belge türü"
            options={typeOptions}
            value={type}
            disabled={replacing !== null}
            onChange={(e) => {
              setType(e.target.value as DocumentType)
              setErrors((x) => ({ ...x, description: undefined }))
            }}
          />
          <TextField
            label={isOther ? 'Açıklama' : 'Açıklama (isteğe bağlı)'}
            placeholder="ör. Yaz stajı kabul yazısı"
            required={isOther}
            maxLength={DESCRIPTION_MAX}
            value={description}
            onChange={(e) => {
              setDescription(e.target.value)
              setErrors((x) => ({ ...x, description: undefined }))
            }}
            error={errors.description}
            hint={isOther ? 'Danışmanınız belgenin ne olduğunu anlayabilsin diye zorunlu.' : undefined}
          />
        </div>

        <FileDropZone accept={ACCEPT_ATTRIBUTE} hint="PDF, JPG veya PNG · en fazla 10 MB" disabled={!canUpload || upload.isPending} onFile={chooseFile} />
        {errors.file ? (
          <p className={styles.fieldError} role="alert">
            {errors.file}
          </p>
        ) : null}

        {file ? (
          <div className={styles.selectedFile}>
            <span className={styles.kind} aria-hidden="true">
              {fileKindLabel(file.name)}
            </span>
            <div className={styles.selectedMain}>
              <div className={styles.selectedTop}>
                <span className={styles.fileName}>{file.name}</span>
                <span className={styles.selectedSize}>
                  {formatFileSize(file.size)}
                  {upload.isPending ? ` · %${progress}` : ''}
                </span>
              </div>
              {upload.isPending ? (
                <div className={styles.progress} role="progressbar" aria-label="Yükleme" aria-valuemin={0} aria-valuemax={100} aria-valuenow={progress}>
                  <div className={styles.progressBar} style={{ width: `${progress}%` }} />
                </div>
              ) : null}
            </div>
            <button
              type="button"
              className={styles.removeButton}
              onClick={cancelOrRemove}
              aria-label={upload.isPending ? 'Yüklemeyi iptal et' : 'Dosyayı kaldır'}
            >
              <X size={18} aria-hidden="true" />
            </button>
          </div>
        ) : null}

        <div className={styles.formActions}>
          {replacing ? (
            <Button type="button" variant="secondary" onClick={onDone} disabled={upload.isPending}>
              Vazgeç
            </Button>
          ) : null}
          <Button type="submit" loading={upload.isPending} disabled={!canUpload}>
            Danışmana gönder
          </Button>
        </div>
      </form>
    </Card>
  )
}

function MyDocuments({
  documents,
  totalCount,
  page,
  onPageChange,
  onReplace,
}: {
  documents: DocumentItem[]
  totalCount: number
  page: number
  onPageChange: (page: number) => void
  onReplace: (item: DocumentItem) => void
}) {
  const [deleting, setDeleting] = useState<DocumentItem | null>(null)
  return (
    <Card title="Yüklediğim belgeler">
      {documents.length === 0 ? (
        <p className={styles.empty}>Henüz belge yüklemediniz.</p>
      ) : (
        <>
          <div className={tableStyles.scroll}>
            <table className={tableStyles.table}>
              <thead>
                <tr>
                  <th scope="col">Dosya</th>
                  <th scope="col">Tür</th>
                  <th scope="col">Yükleme tarihi</th>
                  <th scope="col">Durum</th>
                  <th scope="col">
                    <span className="visually-hidden">İşlemler</span>
                  </th>
                </tr>
              </thead>
              <tbody>
                {documents.map((item) => (
                  <tr key={item.id}>
                    <td className={styles.fileColumn}>
                      <DocumentFileName item={item} />
                    </td>
                    <td>{documentTypeLabels[item.type]}</td>
                    <td className={styles.nowrap}>{formatLocalDate(item.uploadedAt)}</td>
                    <td className={styles.statusColumn}>
                      <DocumentStatusCell item={item} />
                    </td>
                    <td>
                      <div className={styles.rowActions}>
                        {item.canReplace ? (
                          <Button className={styles.smallButton} onClick={() => onReplace(item)}>
                            Düzeltilmiş sürümü yükle
                          </Button>
                        ) : null}
                        {item.canDelete ? (
                          <Button variant="secondary" className={styles.smallButton} onClick={() => setDeleting(item)}>
                            Geri çek
                          </Button>
                        ) : null}
                        <DocumentFileButtons item={item} />
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <Pagination page={page} pageSize={PAGE_SIZE} totalCount={totalCount} itemLabel="belge" onPageChange={onPageChange} />
        </>
      )}
      {deleting ? <DeleteDialog item={deleting} onClose={() => setDeleting(null)} /> : null}
    </Card>
  )
}

function DeleteDialog({ item, onClose }: { item: DocumentItem; onClose: () => void }) {
  const mutation = useDocumentMutation(() => documentsApi.remove(item.id), onClose)
  return (
    <Dialog title="Belgeyi geri çek" onClose={onClose} size="small">
      <div className={styles.dialogForm}>
        {mutation.isError ? <Alert>{errorText(mutation.error, 'Belge geri çekilemedi.')}</Alert> : null}
        <p>"{item.fileName}" danışmanınız incelemeden geri çekilecek ve dosya silinecek.</p>
        <div className={styles.dialogActions}>
          <Button variant="secondary" onClick={onClose}>
            Vazgeç
          </Button>
          <Button onClick={() => mutation.mutate(undefined)} loading={mutation.isPending}>
            Geri çek
          </Button>
        </div>
      </div>
    </Dialog>
  )
}
