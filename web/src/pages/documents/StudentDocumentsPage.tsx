import { useQuery } from '@tanstack/react-query'
import { X } from 'lucide-react'
import { useRef, useState, type FormEvent } from 'react'
import { UploadAbortedError } from '../../api/client'
import { documentCategoriesApi, documentsApi, type DocumentListFilter } from '../../api/documents'
import type { DocumentItem, StudentDocumentCategory } from '../../api/types'
import { Alert } from '../../components/Alert'
import { KvkkNote } from '../../components/KvkkNote'
import { Badge } from '../../components/Badge'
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
  documentLabel,
  fileKindLabel,
  formatFileSize,
  submissionBadge,
} from '../../lib/documents'
import { formatDate, formatLocalDate } from '../../lib/format'
import { errorText } from '../appointments/useAppointmentMutation'
import { DocumentFileButtons, DocumentFileName, DocumentStatusCell } from './DocumentParts'
import { ArchiveTermSelect, DocumentTabs, type DocumentTab } from './DocumentTabs'
import styles from './Documents.module.css'
import { useDocumentMutation } from './useDocumentMutation'

const PAGE_SIZE = 10
const OTHER = 'Other'

/** Yükleme formundaki seçim: "cat:12" (kategori) ya da "Other" (Diğer). */
function categoryChoice(id: number): string {
  return `cat:${id}`
}

/**
 * Öğrencinin belge ekranı (tasarım: "14 · Belge yükleme (öğrenci).png", rapor Senaryo 4, 8.6).
 * Danışmanın açtığı kategoriler üstte; belge açık bir kategoriye ya da "Diğer"e yüklenir. Geçmiş dönemlerin işi bitmiş
 * belgeleri "Arşiv" sekmesindedir. Dosya türü ve boyutu burada ön kontrol edilir; asıl denetim sunucudadır.
 */
export function StudentDocumentsPage() {
  const [page, setPage] = useState(1)
  const [tab, setTab] = useState<DocumentTab>('current')
  const [archiveTerm, setArchiveTerm] = useState('')
  const [replacing, setReplacing] = useState<DocumentItem | null>(null)
  const [choice, setChoice] = useState<string | null>(null)
  const categories = useQuery({ queryKey: ['document-categories', 'student'], queryFn: documentCategoriesApi.forStudent })
  const [academicYear, season] = archiveTerm.split('|')
  const filter: DocumentListFilter =
    tab === 'current' ? { scope: 'Current' } : { scope: 'Archive', academicYear, season: season as DocumentListFilter['season'] }
  const query = useQuery({
    queryKey: ['documents', 'All', page, 'mine', filter],
    queryFn: () => documentsApi.list('All', page, PAGE_SIZE, undefined, filter),
  })
  const openCategories = (categories.data ?? []).filter((c) => c.canUpload)

  const scrollTop = () => window.scrollTo({ top: 0, behavior: 'smooth' })

  return (
    <>
      <PageHeader title="Belgelerim" description="Danışmanınızın istediği belgeleri ve diğer belgelerinizi buradan iletin." />
      {query.isError ? (
        <Alert>{errorText(query.error, 'Belgeler yüklenemedi.')}</Alert>
      ) : query.isPending || categories.isPending ? (
        <Spinner label="Belgeler yükleniyor" />
      ) : (
        <>
          {categories.isError ? <Alert>{errorText(categories.error, 'Danışmanınızın istediği belgeler yüklenemedi.')}</Alert> : null}
          {categories.data && categories.data.length > 0 ? (
            <RequestedDocuments
              categories={categories.data}
              onUpload={(category) => {
                setReplacing(null)
                setChoice(categoryChoice(category.id))
                scrollTop()
              }}
            />
          ) : null}
          <UploadCard
            key={`${replacing?.id ?? 'new'}-${choice ?? ''}`}
            canUpload={query.data.canUpload}
            maxPending={query.data.maxPending}
            categories={openCategories}
            initialChoice={choice}
            replacing={replacing}
            onDone={() => {
              setReplacing(null)
              setChoice(null)
            }}
          />
          <div className={styles.sections}>
            <DocumentTabs
              value={tab}
              onChange={(next) => {
                setTab(next)
                setPage(1)
              }}
            />
            {tab === 'archive' ? (
              <ArchiveTermSelect
                value={archiveTerm}
                onChange={(value) => {
                  setArchiveTerm(value)
                  setPage(1)
                }}
              />
            ) : null}
            <MyDocuments
              title={tab === 'current' ? 'Yüklediğim belgeler' : 'Arşivdeki belgelerim'}
              empty={
                tab === 'current' ? 'Bu dönem belge yüklemediniz.' : 'Arşivde belge yok. Geçmiş dönemlerin incelenmiş belgeleri burada görünür.'
              }
              documents={query.data.items}
              totalCount={query.data.totalCount}
              page={page}
              onPageChange={setPage}
              onReplace={(item) => {
                setReplacing(item)
                setChoice(null)
                scrollTop()
              }}
            />
          </div>
        </>
      )}
    </>
  )
}

/** "Danışmanınızın istediği belgeler": açık ve yakında açılacak kategoriler, son gün ve öğrencinin durumu. */
function RequestedDocuments({
  categories,
  onUpload,
}: {
  categories: StudentDocumentCategory[]
  onUpload: (category: StudentDocumentCategory) => void
}) {
  return (
    <Card title="Danışmanınızın istediği belgeler" className={styles.uploadCard}>
      <ul className={styles.requestList}>
        {categories.map((category) => {
          const badge = submissionBadge(category.status)
          return (
            <li key={category.id} className={styles.categoryRow}>
              <div className={styles.categoryMain}>
                <div className={styles.categoryTitle}>
                  <span className={styles.fileName}>{category.name}</span>
                  <Badge tone={badge.tone}>{badge.label}</Badge>
                </div>
                <div className={styles.cellNote}>
                  {category.state === 'Upcoming'
                    ? `Yükleme ${formatDate(category.opensOn)} tarihinde açılacak · son gün ${formatDate(category.closesOn)}`
                    : `Son gün: ${formatDate(category.closesOn)}`}
                  {category.description ? ` · ${category.description}` : ''}
                </div>
              </div>
              {category.canUpload ? (
                <Button
                  className={styles.smallButton}
                  variant={category.status === 'NotSubmitted' ? 'primary' : 'secondary'}
                  onClick={() => onUpload(category)}
                  aria-label={`${category.name} belgesini yükle`}
                >
                  {category.status === 'NotSubmitted' ? 'Yükle' : 'Yeniden yükle'}
                </Button>
              ) : null}
            </li>
          )
        })}
      </ul>
    </Card>
  )
}

function UploadCard({
  canUpload,
  maxPending,
  categories,
  initialChoice,
  replacing,
  onDone,
}: {
  canUpload: boolean
  maxPending: number
  /** Şu an yüklemeye açık kategoriler */
  categories: StudentDocumentCategory[]
  initialChoice: string | null
  replacing: DocumentItem | null
  onDone: () => void
}) {
  const [choice, setChoice] = useState<string>(initialChoice ?? (categories.length > 0 ? categoryChoice(categories[0].id) : OTHER))
  const [description, setDescription] = useState('')
  const [file, setFile] = useState<File | null>(null)
  const [progress, setProgress] = useState(0)
  const [errors, setErrors] = useState<{ file?: string; description?: string }>({})
  const [sent, setSent] = useState(false)
  const abortRef = useRef<AbortController | null>(null)

  const choiceOptions = replacing
    ? [{ value: 'replacing', label: documentLabel(replacing) }]
    : [
        ...categories.map((c) => ({ value: categoryChoice(c.id), label: `${c.name} (son gün ${formatDate(c.closesOn)})` })),
        { value: OTHER, label: 'Diğer (ne olduğunu açıklamaya yazın)' },
      ]
  const categoryId = !replacing && choice.startsWith('cat:') ? Number(choice.slice(4)) : null
  const isOther = replacing ? replacing.type === 'Other' : choice === OTHER

  const upload = useDocumentMutation(
    (selected: File) => {
      abortRef.current = new AbortController()
      return documentsApi.upload(
        {
          file: selected,
          type: replacing?.type ?? 'Other',
          categoryId,
          description: description.trim() || null,
          replacesDocumentId: replacing?.id ?? null,
        },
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
    if (isOther && !description.trim()) next.description = '"Diğer" için belgenin ne olduğunu yazın.'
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
            label="Belge"
            options={choiceOptions}
            value={replacing ? 'replacing' : choice}
            disabled={replacing !== null}
            onChange={(e) => {
              setChoice(e.target.value)
              setErrors((x) => ({ ...x, description: undefined }))
            }}
          />
          <TextField
            label={isOther ? 'Açıklama' : 'Açıklama (isteğe bağlı)'}
            placeholder={isOther ? 'ör. Burs başvuru formu' : 'ör. İmzalı sürüm'}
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
        <KvkkNote>
          Belgelerinizi yalnızca siz, danışmanınız ve bölüm başkanı açabilir. Belgede gerekmeyen kişisel bilgileri (ör. sağlık
          raporu ayrıntısı) karartabilirsiniz.
        </KvkkNote>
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
  title,
  empty,
  documents,
  totalCount,
  page,
  onPageChange,
  onReplace,
}: {
  title: string
  empty: string
  documents: DocumentItem[]
  totalCount: number
  page: number
  onPageChange: (page: number) => void
  onReplace: (item: DocumentItem) => void
}) {
  const [deleting, setDeleting] = useState<DocumentItem | null>(null)
  return (
    <Card title={title}>
      {documents.length === 0 ? (
        <p className={styles.empty}>{empty}</p>
      ) : (
        <>
          <div className={tableStyles.scroll}>
            <table className={tableStyles.table}>
              <thead>
                <tr>
                  <th scope="col">Dosya</th>
                  <th scope="col">Belge</th>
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
                    <td>{documentLabel(item)}</td>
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
