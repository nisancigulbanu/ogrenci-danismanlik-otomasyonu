import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Plus } from 'lucide-react'
import { useMemo, useState, type FormEvent } from 'react'
import { documentCategoriesApi } from '../../api/documents'
import type { CategoryStudentOption, DocumentCategoryDetail, DocumentCategoryItem, DocumentCategoryRequest } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { Checkbox } from '../../components/Checkbox'
import { Dialog } from '../../components/Dialog'
import { SearchInput } from '../../components/SearchInput'
import { Select } from '../../components/Select'
import { Spinner } from '../../components/Spinner'
import tableStyles from '../../components/Table.module.css'
import { TextField } from '../../components/TextField'
import { CATEGORY_NAME_MAX, categoryDateRange, categoryStateBadge, DESCRIPTION_MAX, submissionBadge } from '../../lib/documents'
import { formatLocalDate, todayIsoDate } from '../../lib/format'
import { errorText } from '../appointments/useAppointmentMutation'
import styles from './Documents.module.css'

/** "2027-06-01" + 14 gün → "2027-06-15" */
function addDays(isoDate: string, days: number): string {
  const date = new Date(`${isoDate}T00:00:00Z`)
  date.setUTCDate(date.getUTCDate() + days)
  return date.toISOString().slice(0, 10)
}

/** Kategoriyi değiştiren istek; kategoriler, belge listeleri ve bildirimler yenilenir. */
function useCategoryMutation<TVariables, TResult>(mutationFn: (variables: TVariables) => Promise<TResult>, onSuccess?: (result: TResult) => void) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn,
    onSuccess: async (result) => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['document-categories'] }),
        queryClient.invalidateQueries({ queryKey: ['documents'] }),
        queryClient.invalidateQueries({ queryKey: ['archive'] }),
      ])
      onSuccess?.(result)
    },
  })
}

/**
 * Danışmanın "Belge kategorilerim" kartı (8.6): istediği belge için kategori açar, seçtiği öğrenciler tarih aralığında
 * yükler. Satırda durum, kaç öğrencinin yüklediği ve bekleyen belge sayısı; düğmeleri sunucunun can* bayrakları belirler.
 */
export function DocumentCategoriesCard({ onShowDocuments }: { onShowDocuments: (category: DocumentCategoryItem) => void }) {
  const [showArchived, setShowArchived] = useState(false)
  const [editing, setEditing] = useState<DocumentCategoryItem | 'new' | null>(null)
  const [viewing, setViewing] = useState<DocumentCategoryItem | null>(null)
  const [closing, setClosing] = useState<DocumentCategoryItem | null>(null)
  const [deleting, setDeleting] = useState<DocumentCategoryItem | null>(null)
  const query = useQuery({
    queryKey: ['document-categories', showArchived],
    queryFn: () => documentCategoriesApi.list(showArchived),
  })
  const archiveMutation = useCategoryMutation((id: number) => documentCategoriesApi.archive(id))

  return (
    <Card
      title="Belge kategorilerim"
      actions={
        <Button className={styles.smallButton} onClick={() => setEditing('new')}>
          <Plus size={16} aria-hidden="true" /> Yeni kategori
        </Button>
      }
    >
      <p className={styles.cardIntro}>
        İstediğiniz belge için kategori açın; seçtiğiniz öğrenciler belgeyi açık olduğu tarihler arasında bu kategoriye yükler.
      </p>
      <div className={styles.categoryToolbar}>
        <Checkbox
          label="Arşivlenen kategorileri göster"
          checked={showArchived}
          onChange={(e) => setShowArchived(e.target.checked)}
        />
      </div>
      {archiveMutation.isError ? <Alert>{errorText(archiveMutation.error, 'Kategori arşive kaldırılamadı.')}</Alert> : null}
      {query.isError ? (
        <Alert>{errorText(query.error, 'Kategoriler yüklenemedi.')}</Alert>
      ) : query.isPending ? (
        <Spinner label="Kategoriler yükleniyor" />
      ) : query.data.length === 0 ? (
        <p className={styles.empty}>{showArchived ? 'Henüz kategori yok.' : 'Henüz kategori açmadınız.'}</p>
      ) : (
        <ul className={styles.categoryList}>
          {query.data.map((category) => {
            const badge = categoryStateBadge(category.state)
            return (
              <li key={category.id} className={styles.categoryRow}>
                <div className={styles.categoryMain}>
                  <div className={styles.categoryTitle}>
                    <span className={styles.fileName}>{category.name}</span>
                    <Badge tone={badge.tone}>{badge.label}</Badge>
                    {category.isArchived ? <Badge tone="neutral">Arşivde</Badge> : null}
                  </div>
                  <div className={styles.cellNote}>
                    {categoryDateRange(category.opensOn, category.closesOn)} · {category.submittedCount}/{category.studentCount} öğrenci
                    yükledi
                    {category.pendingCount > 0 ? ` · ${category.pendingCount} belge incelenmeyi bekliyor` : ''}
                  </div>
                </div>
                <div className={styles.rowActions}>
                  <Button variant="secondary" className={styles.smallButton} onClick={() => setViewing(category)}>
                    Kim yükledi
                  </Button>
                  {category.documentCount > 0 ? (
                    <Button variant="secondary" className={styles.smallButton} onClick={() => onShowDocuments(category)}>
                      Belgeleri göster
                    </Button>
                  ) : null}
                  {category.canEdit ? (
                    <Button variant="secondary" className={styles.smallButton} onClick={() => setEditing(category)}>
                      Düzenle
                    </Button>
                  ) : null}
                  {category.canClose ? (
                    <Button variant="secondary" className={styles.smallButton} onClick={() => setClosing(category)}>
                      Kapat
                    </Button>
                  ) : null}
                  {category.canArchive ? (
                    <Button
                      variant="secondary"
                      className={styles.smallButton}
                      onClick={() => archiveMutation.mutate(category.id)}
                      loading={archiveMutation.isPending && archiveMutation.variables === category.id}
                    >
                      Arşive kaldır
                    </Button>
                  ) : null}
                  {category.canDelete ? (
                    <Button variant="secondary" className={styles.smallButton} onClick={() => setDeleting(category)}>
                      Sil
                    </Button>
                  ) : null}
                </div>
              </li>
            )
          })}
        </ul>
      )}
      {editing ? <CategoryFormDialog category={editing === 'new' ? null : editing} onClose={() => setEditing(null)} /> : null}
      {viewing ? <CategoryDetailDialog category={viewing} onClose={() => setViewing(null)} /> : null}
      {closing ? <CloseCategoryDialog category={closing} onClose={() => setClosing(null)} /> : null}
      {deleting ? <DeleteCategoryDialog category={deleting} onClose={() => setDeleting(null)} /> : null}
    </Card>
  )
}

/** Yeni kategori / düzenleme: düzenlemede mevcut öğrenciler ayrıntıdan yüklenir. */
function CategoryFormDialog({ category, onClose }: { category: DocumentCategoryItem | null; onClose: () => void }) {
  const options = useQuery({ queryKey: ['document-categories', 'student-options'], queryFn: documentCategoriesApi.studentOptions })
  const detail = useQuery({
    queryKey: ['document-categories', category?.id],
    queryFn: () => documentCategoriesApi.get(category!.id),
    enabled: category !== null,
  })
  const title = category ? 'Kategoriyi düzenle' : 'Yeni belge kategorisi'

  return (
    <Dialog title={title} onClose={onClose} closeOnBackdrop={false}>
      {options.isError || detail.isError ? (
        <Alert>{errorText(options.error ?? detail.error, 'Öğrenciler yüklenemedi.')}</Alert>
      ) : options.isPending || (category !== null && detail.isPending) ? (
        <Spinner label="Öğrenciler yükleniyor" />
      ) : (
        <CategoryForm options={options.data} detail={category ? detail.data! : null} onClose={onClose} />
      )}
    </Dialog>
  )
}

function CategoryForm({
  options,
  detail,
  onClose,
}: {
  options: CategoryStudentOption[]
  detail: DocumentCategoryDetail | null
  onClose: () => void
}) {
  const today = todayIsoDate()
  const [name, setName] = useState(detail?.category.name ?? '')
  const [description, setDescription] = useState(detail?.category.description ?? '')
  const [opensOn, setOpensOn] = useState(detail?.category.opensOn ?? today)
  const [closesOn, setClosesOn] = useState(detail?.category.closesOn ?? addDays(today, 14))
  const [selected, setSelected] = useState<Set<number>>(() => new Set(detail?.students.map((s) => s.studentId) ?? []))
  const [search, setSearch] = useState('')
  const [classYear, setClassYear] = useState('')
  const [errors, setErrors] = useState<{ name?: string; dates?: string; students?: string }>({})

  // Kategoride olup artık danışmanın öğrencisi olmayanlar da listede kalır (çıkarılabilsin diye)
  const students = useMemo(() => {
    const known = new Set(options.map((o) => o.id))
    const former = (detail?.students ?? [])
      .filter((s) => !known.has(s.studentId))
      .map((s) => ({ id: s.studentId, studentNumber: s.studentNumber, firstName: s.firstName, lastName: s.lastName, classYear: s.classYear, former: true }))
    return [...options.map((o) => ({ ...o, former: false })), ...former]
  }, [options, detail])
  const classYears = [...new Set(students.map((s) => s.classYear))].sort((a, b) => a - b)
  const needle = search.trim().toLocaleLowerCase('tr-TR')
  const visible = students.filter(
    (s) =>
      (!classYear || s.classYear === Number(classYear)) &&
      (!needle || `${s.firstName} ${s.lastName} ${s.studentNumber}`.toLocaleLowerCase('tr-TR').includes(needle)),
  )

  const mutation = useCategoryMutation(
    (request: DocumentCategoryRequest) =>
      detail ? documentCategoriesApi.update(detail.category.id, request) : documentCategoriesApi.create(request),
    onClose,
  )

  const toggle = (id: number, on: boolean) => {
    setSelected((current) => {
      const next = new Set(current)
      if (on) next.add(id)
      else next.delete(id)
      return next
    })
    setErrors((e) => ({ ...e, students: undefined }))
  }

  const submit = (event: FormEvent) => {
    event.preventDefault()
    const next: typeof errors = {}
    if (!name.trim()) next.name = 'Kategorinin adını yazın.'
    if (!opensOn || !closesOn) next.dates = 'Açılış ve son günü seçin.'
    else if (closesOn < opensOn) next.dates = 'Son gün, açılış gününden önce olamaz.'
    if (selected.size === 0) next.students = 'Kategorinin açılacağı en az bir öğrenci seçin.'
    setErrors(next)
    if (next.name || next.dates || next.students) return
    mutation.mutate({ name: name.trim(), description: description.trim() || null, opensOn, closesOn, studentIds: [...selected] })
  }

  return (
    <form className={styles.dialogForm} onSubmit={submit} noValidate>
      {mutation.isError ? <Alert>{errorText(mutation.error, 'Kategori kaydedilemedi.')}</Alert> : null}
      <TextField
        label="Kategori adı"
        placeholder="ör. Staj defteri"
        required
        maxLength={CATEGORY_NAME_MAX}
        value={name}
        onChange={(e) => {
          setName(e.target.value)
          setErrors((x) => ({ ...x, name: undefined }))
        }}
        error={errors.name}
      />
      <div className={styles.presetChips} aria-label="Hazır kategori adları">
        {['Ders kayıt formu', 'Staj defteri', 'Staj başvuru formu', 'Muafiyet dilekçesi'].map((preset) => (
          <button
            key={preset}
            type="button"
            className={styles.presetChip}
            onClick={() => {
              setName(preset)
              setErrors((x) => ({ ...x, name: undefined }))
            }}
          >
            {preset}
          </button>
        ))}
      </div>
      <TextField
        label="Açıklama (isteğe bağlı)"
        placeholder="ör. Kurum onay sayfasıyla birlikte yükleyin"
        maxLength={DESCRIPTION_MAX}
        value={description}
        onChange={(e) => setDescription(e.target.value)}
      />
      <div className={styles.dateRow}>
        <TextField
          label="Açılış günü"
          type="date"
          required
          value={opensOn}
          onChange={(e) => {
            setOpensOn(e.target.value)
            setErrors((x) => ({ ...x, dates: undefined }))
          }}
        />
        <TextField
          label="Son gün"
          type="date"
          required
          min={opensOn}
          value={closesOn}
          onChange={(e) => {
            setClosesOn(e.target.value)
            setErrors((x) => ({ ...x, dates: undefined }))
          }}
          error={errors.dates}
        />
      </div>
      <p className={styles.cellNote}>
        {detail ? '' : 'Seçtiğiniz öğrencilere sistem içinde bildirim gider; sonradan eklediklerinize de gider. '}
        Son gün yaklaşınca henüz yüklemeyenlere otomatik hatırlatma maili gider.
      </p>

      <fieldset className={styles.studentPicker}>
        <legend className={styles.pickerLegend}>
          Öğrenciler <span className={styles.cellNote}>· {selected.size} öğrenci seçildi</span>
        </legend>
        <div className={styles.pickerToolbar}>
          <SearchInput label="Öğrenci ara" placeholder="Ad, soyad veya numara" value={search} onChange={(e) => setSearch(e.target.value)} />
          <Select
            label="Sınıf"
            value={classYear}
            onChange={(e) => setClassYear(e.target.value)}
            options={[{ value: '', label: 'Tüm sınıflar' }, ...classYears.map((y) => ({ value: String(y), label: `${y}. sınıf` }))]}
          />
        </div>
        <div className={styles.pickerActions}>
          <Button type="button" variant="secondary" className={styles.smallButton} onClick={() => visible.forEach((s) => toggle(s.id, true))}>
            Görünenlerin hepsini seç
          </Button>
          <Button type="button" variant="secondary" className={styles.smallButton} onClick={() => setSelected(new Set())}>
            Seçimi temizle
          </Button>
        </div>
        {visible.length === 0 ? (
          <p className={styles.empty}>Aramaya uyan öğrenci yok.</p>
        ) : (
          <ul className={styles.pickerList}>
            {visible.map((s) => (
              <li key={s.id}>
                <Checkbox
                  label={`${s.firstName} ${s.lastName} · ${s.studentNumber} · ${s.classYear}. sınıf${s.former ? ' (artık danışmanınız değil)' : ''}`}
                  checked={selected.has(s.id)}
                  onChange={(e) => toggle(s.id, e.target.checked)}
                />
              </li>
            ))}
          </ul>
        )}
        {errors.students ? (
          <p className={styles.fieldError} role="alert">
            {errors.students}
          </p>
        ) : null}
      </fieldset>

      <div className={styles.dialogActions}>
        <Button type="button" variant="secondary" onClick={onClose}>
          Vazgeç
        </Button>
        <Button type="submit" loading={mutation.isPending}>
          {detail ? 'Kaydet' : 'Kategoriyi aç'}
        </Button>
      </div>
    </form>
  )
}

/** Kim yükledi, kim yüklemedi: yüklemeyenler önce. */
function CategoryDetailDialog({ category, onClose }: { category: DocumentCategoryItem; onClose: () => void }) {
  const query = useQuery({ queryKey: ['document-categories', category.id], queryFn: () => documentCategoriesApi.get(category.id) })
  return (
    <Dialog title={category.name} onClose={onClose}>
      {query.isError ? (
        <Alert>{errorText(query.error, 'Kategori yüklenemedi.')}</Alert>
      ) : query.isPending ? (
        <Spinner label="Öğrenciler yükleniyor" />
      ) : (
        <div className={styles.dialogForm}>
          <p>
            {categoryDateRange(query.data.category.opensOn, query.data.category.closesOn)} · {query.data.category.submittedCount}/
            {query.data.category.studentCount} öğrenci yükledi
            {query.data.category.description ? ` · ${query.data.category.description}` : ''}
          </p>
          <div className={tableStyles.scroll}>
            <table className={tableStyles.table}>
              <thead>
                <tr>
                  <th scope="col">Öğrenci</th>
                  <th scope="col">Sınıf</th>
                  <th scope="col">Durum</th>
                  <th scope="col">Son yükleme</th>
                </tr>
              </thead>
              <tbody>
                {query.data.students.map((s) => {
                  const badge = submissionBadge(s.status)
                  return (
                    <tr key={s.studentId}>
                      <td>
                        {s.firstName} {s.lastName}
                        <div className={styles.cellNote}>
                          {s.studentNumber}
                          {s.isActiveAdvisee ? '' : ' · artık danışmanınız değil'}
                        </div>
                      </td>
                      <td>{s.classYear}. sınıf</td>
                      <td>
                        <Badge tone={badge.tone}>{badge.label}</Badge>
                      </td>
                      <td className={styles.nowrap}>{s.lastUploadedAt ? formatLocalDate(s.lastUploadedAt) : '—'}</td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
          <div className={styles.dialogActions}>
            <Button variant="secondary" onClick={onClose}>
              Kapat
            </Button>
          </div>
        </div>
      )}
    </Dialog>
  )
}

function CloseCategoryDialog({ category, onClose }: { category: DocumentCategoryItem; onClose: () => void }) {
  const mutation = useCategoryMutation(() => documentCategoriesApi.close(category.id), onClose)
  return (
    <Dialog title="Kategoriyi kapat" onClose={onClose} size="small">
      <div className={styles.dialogForm}>
        {mutation.isError ? <Alert>{errorText(mutation.error, 'Kategori kapatılamadı.')}</Alert> : null}
        <p>
          "{category.name}" son günden önce kapatılacak; öğrenciler artık yeni belge yükleyemez. Düzeltme istediğiniz belgelerin
          düzeltilmiş sürümü yine gönderilebilir.
        </p>
        <div className={styles.dialogActions}>
          <Button variant="secondary" onClick={onClose}>
            Vazgeç
          </Button>
          <Button onClick={() => mutation.mutate(undefined)} loading={mutation.isPending}>
            Kategoriyi kapat
          </Button>
        </div>
      </div>
    </Dialog>
  )
}

function DeleteCategoryDialog({ category, onClose }: { category: DocumentCategoryItem; onClose: () => void }) {
  const mutation = useCategoryMutation(() => documentCategoriesApi.remove(category.id), onClose)
  return (
    <Dialog title="Kategoriyi sil" onClose={onClose} size="small">
      <div className={styles.dialogForm}>
        {mutation.isError ? <Alert>{errorText(mutation.error, 'Kategori silinemedi.')}</Alert> : null}
        <p>"{category.name}" silinecek. Bu kategoriye henüz belge yüklenmedi.</p>
        <div className={styles.dialogActions}>
          <Button variant="secondary" onClick={onClose}>
            Vazgeç
          </Button>
          <Button onClick={() => mutation.mutate(undefined)} loading={mutation.isPending}>
            Sil
          </Button>
        </div>
      </div>
    </Dialog>
  )
}
