import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Plus } from 'lucide-react'
import { useState, type FormEvent } from 'react'
import { ApiError } from '../../api/client'
import { curriculumApi } from '../../api/curriculum'
import type { CurriculumCourseItem, CurriculumDetail } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { Dialog } from '../../components/Dialog'
import { SearchInput } from '../../components/SearchInput'
import { Select } from '../../components/Select'
import { Spinner } from '../../components/Spinner'
import tableStyles from '../../components/Table.module.css'
import { TextField } from '../../components/TextField'
import { formatDateTime } from '../../lib/format'
import { useDebouncedValue } from '../../lib/useDebouncedValue'
import styles from './CurriculumSection.module.css'

// Sunucudaki CurriculumRules ile aynı sınırlar (asıl kontrol sunucudadır)
const MAX_SEMESTER = 12
const MAX_GRADUATION_ECTS = 400

const semesterOptions = Array.from({ length: MAX_SEMESTER }, (_, i) => ({ value: String(i + 1), label: `${i + 1}. yarıyıl` }))
const typeOptions = [
  { value: 'mandatory', label: 'Zorunlu' },
  { value: 'elective', label: 'Seçmeli' },
]

/**
 * Bölüm müfredatı (rapor Bölüm 4 ve 8.2: bölüm yetkilisi web sitesindeki ders planını girer). Dersler OBİS kataloğundan
 * seçilir; yarıyıl ve zorunlu/seçmeli belirlenir. Değişiklikten sonra öğrencilerin eksik ders uyarıları sunucuda yenilenir.
 */
export function CurriculumSection() {
  const query = useQuery({ queryKey: ['curriculum'], queryFn: curriculumApi.get })
  const [dialog, setDialog] = useState<{ mode: 'add' } | { mode: 'edit'; course: CurriculumCourseItem } | null>(null)
  const [removing, setRemoving] = useState<CurriculumCourseItem | null>(null)

  return (
    <Card
      title="Müfredat"
      actions={
        query.data?.exists ? (
          <Button type="button" variant="secondary" onClick={() => setDialog({ mode: 'add' })}>
            <Plus size={16} aria-hidden="true" /> Ders ekle
          </Button>
        ) : null
      }
    >
      {query.isError ? (
        <Alert>{query.error instanceof ApiError ? query.error.message : 'Müfredat yüklenemedi.'}</Alert>
      ) : query.isPending ? (
        <Spinner label="Müfredat yükleniyor" />
      ) : (
        <>
          <CurriculumForm curriculum={query.data} />
          {query.data.exists ? (
            <SemesterTables courses={query.data.courses} onEdit={(course) => setDialog({ mode: 'edit', course })} onRemove={setRemoving} />
          ) : null}
        </>
      )}

      {dialog ? (
        <CurriculumCourseDialog course={dialog.mode === 'edit' ? dialog.course : undefined} onClose={() => setDialog(null)} />
      ) : null}
      {removing ? <RemoveCourseDialog course={removing} onClose={() => setRemoving(null)} /> : null}
    </Card>
  )
}

function CurriculumForm({ curriculum }: { curriculum: CurriculumDetail }) {
  const queryClient = useQueryClient()
  const [name, setName] = useState(curriculum.name)
  const [ects, setEcts] = useState(String(curriculum.graduationEcts))
  const [errors, setErrors] = useState<{ name?: string; ects?: string }>({})
  const [saved, setSaved] = useState(false)

  const mutation = useMutation({
    mutationFn: () => curriculumApi.save({ name: name.trim(), graduationEcts: Number(ects) }),
    onSuccess: (detail) => {
      queryClient.setQueryData(['curriculum'], detail)
      setSaved(true)
    },
  })

  const submit = (event: FormEvent) => {
    event.preventDefault()
    const found: typeof errors = {}
    if (!name.trim()) found.name = 'Müfredat adını girin.'
    const value = Number(ects)
    if (!/^\d+$/.test(ects) || value < 1 || value > MAX_GRADUATION_ECTS) found.ects = `1 ile ${MAX_GRADUATION_ECTS} arasında tam sayı girin.`
    setErrors(found)
    setSaved(false)
    if (Object.keys(found).length === 0) mutation.mutate()
  }

  return (
    <form className={styles.form} onSubmit={submit} noValidate>
      {curriculum.exists ? (
        <p className={styles.muted}>Son güncelleme: {formatDateTime(curriculum.updatedAt!)}</p>
      ) : (
        <Alert variant="info">Bölüm müfredatı henüz girilmedi. Adını ve mezuniyet AKTS'sini kaydedip dersleri ekleyin.</Alert>
      )}
      {mutation.isError ? <Alert>{mutation.error instanceof ApiError ? mutation.error.message : 'Müfredat kaydedilemedi.'}</Alert> : null}
      {saved ? <Alert variant="info">Müfredat bilgileri kaydedildi.</Alert> : null}
      <div className={styles.formRow}>
        <TextField label="Müfredat adı" value={name} onChange={(e) => setName(e.target.value)} error={errors.name} />
        <TextField
          label="Mezuniyet AKTS'si"
          inputMode="numeric"
          value={ects}
          onChange={(e) => setEcts(e.target.value)}
          error={errors.ects}
        />
        <div className={styles.formAction}>
          <Button type="submit" loading={mutation.isPending}>
            {curriculum.exists ? 'Kaydet' : 'Müfredatı oluştur'}
          </Button>
        </div>
      </div>
    </form>
  )
}

function SemesterTables({
  courses,
  onEdit,
  onRemove,
}: {
  courses: CurriculumCourseItem[]
  onEdit: (course: CurriculumCourseItem) => void
  onRemove: (course: CurriculumCourseItem) => void
}) {
  if (courses.length === 0) {
    return <p className={styles.muted}>Müfredatta henüz ders yok. "Ders ekle" ile OBİS ders listesinden ekleyin.</p>
  }
  const semesters = [...new Set(courses.map((c) => c.semester))].sort((a, b) => a - b)
  const mandatory = courses.filter((c) => c.isMandatory)
  return (
    <div className={styles.semesters}>
      <p className={styles.muted}>
        {mandatory.length} zorunlu ({mandatory.reduce((sum, c) => sum + c.ects, 0)} AKTS) ve {courses.length - mandatory.length} seçmeli
        ders
      </p>
      {semesters.map((semester) => {
        const rows = courses.filter((c) => c.semester === semester)
        return (
          <section key={semester} aria-label={`${semester}. yarıyıl`}>
            <h3 className={styles.semesterTitle}>
              {semester}. yarıyıl <span className={styles.muted}>· {rows.reduce((sum, c) => sum + c.ects, 0)} AKTS</span>
            </h3>
            <div className={tableStyles.scroll}>
              <table className={tableStyles.table}>
                <thead>
                  <tr>
                    <th scope="col">Kod</th>
                    <th scope="col">Ders</th>
                    <th scope="col">AKTS</th>
                    <th scope="col">Tür</th>
                    <th scope="col">
                      <span className="visually-hidden">İşlem</span>
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {rows.map((course) => (
                    <tr key={course.id}>
                      <td className={tableStyles.numeric}>{course.code}</td>
                      <td className={tableStyles.strong}>{course.name}</td>
                      <td className={tableStyles.numeric}>{course.ects}</td>
                      <td>{course.isMandatory ? <Badge tone="info">Zorunlu</Badge> : <Badge>Seçmeli</Badge>}</td>
                      <td>
                        <div className={styles.rowActions}>
                          <button type="button" className={styles.linkButton} onClick={() => onEdit(course)}>
                            Düzenle<span className="visually-hidden">: {course.code}</span>
                          </button>
                          <button type="button" className={styles.linkButton} onClick={() => onRemove(course)}>
                            Kaldır<span className="visually-hidden">: {course.code}</span>
                          </button>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>
        )
      })}
    </div>
  )
}

/** Ders ekleme (OBİS kataloğundan arayıp seçerek) veya düzenleme (yarıyıl, tür) penceresi. */
function CurriculumCourseDialog({ course, onClose }: { course?: CurriculumCourseItem; onClose: () => void }) {
  const queryClient = useQueryClient()
  const [search, setSearch] = useState('')
  const debounced = useDebouncedValue(search.trim())
  const [courseId, setCourseId] = useState('')
  const [semester, setSemester] = useState(String(course?.semester ?? 1))
  const [type, setType] = useState(course?.isMandatory === false ? 'elective' : 'mandatory')
  const [error, setError] = useState<string>()

  const searchQuery = useQuery({
    queryKey: ['courses', debounced],
    queryFn: () => curriculumApi.searchCourses(debounced),
    enabled: !course,
  })

  const mutation = useMutation({
    mutationFn: () =>
      course
        ? curriculumApi.updateCourse(course.id, { semester: Number(semester), isMandatory: type === 'mandatory' })
        : curriculumApi.addCourse({ courseId: Number(courseId), semester: Number(semester), isMandatory: type === 'mandatory' }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['curriculum'] })
      onClose()
    },
  })

  const submit = (event: FormEvent) => {
    event.preventDefault()
    if (!course && !courseId) {
      setError('Bir ders seçin.')
      return
    }
    setError(undefined)
    mutation.mutate()
  }

  // Müfredatta zaten olan dersler seçilemez; hiç seçenek kalmazsa bunu açıkça söyle
  const available = (searchQuery.data ?? []).filter((c) => !c.inCurriculum)
  const courseOptions = [
    {
      value: '',
      label: searchQuery.isPending
        ? 'Aranıyor…'
        : available.length > 0
          ? 'Ders seçin'
          : 'Uygun ders yok, kod veya adla arayın',
    },
    ...available.map((c) => ({ value: String(c.id), label: `${c.code} — ${c.name} (${c.ects} AKTS)` })),
  ]

  return (
    <Dialog title={course ? `${course.code} dersini düzenle` : 'Müfredata ders ekle'} onClose={onClose} size="small" closeOnBackdrop={false}>
      <form className={styles.form} onSubmit={submit} noValidate>
        {mutation.isError ? <Alert>{mutation.error instanceof ApiError ? mutation.error.message : 'Kaydedilemedi.'}</Alert> : null}
        {course ? (
          <p>
            <strong>{course.code}</strong> {course.name} · {course.ects} AKTS
          </p>
        ) : (
          <>
            <SearchInput
              label="OBİS ders listesinde ara"
              placeholder="Ders kodu veya adı"
              value={search}
              onChange={(e) => setSearch(e.target.value)}
            />
            <div>
              <Select label="Ders" options={courseOptions} value={courseId} onChange={(e) => setCourseId(e.target.value)} />
              {error ? <p className={styles.error}>{error}</p> : null}
              <p className={styles.hint}>Müfredatta zaten olan dersler listelenmez. Ders bilgileri OBİS'ten gelir.</p>
            </div>
          </>
        )}
        <div className={styles.dialogRow}>
          <Select label="Yarıyıl" options={semesterOptions} value={semester} onChange={(e) => setSemester(e.target.value)} />
          <Select label="Tür" options={typeOptions} value={type} onChange={(e) => setType(e.target.value)} />
        </div>
        <div className={styles.actions}>
          <Button type="button" variant="secondary" onClick={onClose}>
            Vazgeç
          </Button>
          <Button type="submit" loading={mutation.isPending}>
            {course ? 'Kaydet' : 'Ekle'}
          </Button>
        </div>
      </form>
    </Dialog>
  )
}

function RemoveCourseDialog({ course, onClose }: { course: CurriculumCourseItem; onClose: () => void }) {
  const queryClient = useQueryClient()
  const mutation = useMutation({
    mutationFn: () => curriculumApi.removeCourse(course.id),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['curriculum'] })
      onClose()
    },
  })
  return (
    <Dialog title="Dersi müfredattan kaldır" onClose={onClose} size="small">
      <div className={styles.form}>
        {mutation.isError ? <Alert>{mutation.error instanceof ApiError ? mutation.error.message : 'Kaldırılamadı.'}</Alert> : null}
        <p>
          <strong>{course.code}</strong> {course.name} müfredattan kaldırılsın mı? Öğrencilerin eksik ders hesabı ve uyarılar yeniden
          değerlendirilir.
        </p>
        <div className={styles.actions}>
          <Button type="button" variant="secondary" onClick={onClose}>
            Vazgeç
          </Button>
          <Button type="button" loading={mutation.isPending} onClick={() => mutation.mutate()}>
            Kaldır
          </Button>
        </div>
      </div>
    </Dialog>
  )
}
