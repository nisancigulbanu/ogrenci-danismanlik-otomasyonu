import { keepPreviousData, useMutation, useQuery } from '@tanstack/react-query'
import { Download, Lock, Mail, MessagesSquare, X } from 'lucide-react'
import { useEffect, useState } from 'react'
import { Link, useSearchParams } from 'react-router'
import { ApiError } from '../../api/client'
import { meetingNotesApi } from '../../api/meetingNotes'
import { studentsApi, type StudentListParams } from '../../api/students'
import type { StudentListItem, StudentStatus } from '../../api/types'
import { Alert } from '../../components/Alert'
import { advisorAssignmentsApi } from '../../api/advisorAssignments'
import { infoFormsApi } from '../../api/infoForms'
import { Badge } from '../../components/Badge'
import { Button } from '../../components/Button'
import { Checkbox } from '../../components/Checkbox'
import { TextField } from '../../components/TextField'
import { conditionParam } from '../../lib/customFilter'
import { saveBlob } from '../../lib/documents'
import {
  activeFilterChips,
  advancedKeys,
  advancedParams,
  bloodTypeFilters,
  flagValue,
  formStatusFilters,
  scholarshipFilters,
  yesNoOptions,
} from '../../lib/studentFilters'
import { errorText } from '../appointments/useAppointmentMutation'
import { FormStatusBadge } from '../infoForm/FormProgress'
import { CustomFilter } from './CustomFilter'
import { MeetingNotesExportDialog } from './MeetingNotesExportDialog'
import { ComposeEmailDialog } from '../emails/ComposeEmailDialog'
import { PageHeader } from '../../components/PageHeader'
import { Pagination } from '../../components/Pagination'
import { SearchInput } from '../../components/SearchInput'
import { Select } from '../../components/Select'
import { Spinner } from '../../components/Spinner'
import tableStyles from '../../components/Table.module.css'
import { formatDate, formatGpa, studentStatusLabels } from '../../lib/format'
import { useDebouncedValue } from '../../lib/useDebouncedValue'
import styles from './StudentListPage.module.css'

const PAGE_SIZE = 20

/** GANO aralığı seçenekleri → API parametreleri (ortalamalar iki basamaklı olduğu için üst sınırlar .99). */
const gpaRanges: Record<string, { label: string; min?: number; max?: number }> = {
  '': { label: 'Tümü' },
  lt2: { label: '2.00 altı', max: 1.99 },
  '2-2.5': { label: '2.00 – 2.49', min: 2.0, max: 2.49 },
  '2.5-3': { label: '2.50 – 2.99', min: 2.5, max: 2.99 },
  gte3: { label: '3.00 ve üzeri', min: 3.0 },
}

/** "Takip" filtresi (uyarı / takip işareti): adres çubuğundaki Türkçe değer → API değeri. */
const followUpFilters: Record<string, { label: string; value?: 'attention' | 'normal' }> = {
  '': { label: 'Tümü' },
  dikkat: { label: 'Dikkat', value: 'attention' },
  normal: { label: 'Normal', value: 'normal' },
}

/** "Öğrenim durumu" filtresi (OBİS): adres çubuğundaki Türkçe değer → API değeri. Sıra: en sık kullanılandan. */
const obisStatusFilters: Record<string, { label: string; value?: StudentStatus }> = {
  '': { label: 'Tümü' },
  aktif: { label: studentStatusLabels.Active, value: 'Active' },
  dondurmus: { label: studentStatusLabels.Frozen, value: 'Frozen' },
  erasmus: { label: studentStatusLabels.Erasmus, value: 'Erasmus' },
  farabi: { label: studentStatusLabels.Farabi, value: 'Farabi' },
  mevlana: { label: studentStatusLabels.Mevlana, value: 'Mevlana' },
  mezun: { label: studentStatusLabels.Graduated, value: 'Graduated' },
  'kaydi-silinmis': { label: studentStatusLabels.Withdrawn, value: 'Withdrawn' },
  'yatay-gecis': { label: studentStatusLabels.TransferredOut, value: 'TransferredOut' },
  disiplin: { label: studentStatusLabels.DisciplinarySuspension, value: 'DisciplinarySuspension' },
}

/** "Mezun olabilir" filtresi (OBİS işareti, durumdan bağımsız). */
const canGraduateFilters: Record<string, { label: string; value?: boolean }> = {
  '': { label: 'Tümü' },
  evet: { label: 'Evet', value: true },
  hayir: { label: 'Hayır', value: false },
}

const classOptions = [
  { value: '', label: 'Tümü' },
  ...[1, 2, 3, 4].map((year) => ({ value: String(year), label: `${year}. sınıf` })),
]

/** Adres çubuğundaki değer seçeneklerden biri değilse filtre uygulanmaz. */
function pick<T>(options: Record<string, T>, value: string | null): string {
  return value && value in options ? value : ''
}

/**
 * Öğrenci listesi (tasarım: "5 · Öğrenci listesi.png").
 * mode="advisor": danışmanın aktif öğrencileri. mode="department": bölüm başkanı, bölümün tüm öğrencileri; danışmanın
 * gördüğü bilgilerin aynısı + danışman sütunu (yetki sunucuda: IStudentAccessPolicy).
 * Filtreler adres çubuğunda tutulur: geri dönünce kaybolmaz, bağlantı paylaşılabilir.
 */
export function StudentListPage({ mode }: { mode: 'advisor' | 'department' }) {
  const isAdvisor = mode === 'advisor'
  const [searchParams, setSearchParams] = useSearchParams()
  const page = Math.max(1, Number(searchParams.get('sayfa')) || 1)
  const classYear = searchParams.get('sinif') ?? ''
  const gpaRange = pick(gpaRanges, searchParams.get('gano'))
  const followUpKey = pick(followUpFilters, searchParams.get('durum'))
  const obisStatusKey = pick(obisStatusFilters, searchParams.get('ogrenimDurumu'))
  const canGraduateKey = pick(canGraduateFilters, searchParams.get('mezunOlabilir'))

  // Arama kutusu anında güncellenir, istek 300 ms bekledikten sonra gider
  const [searchText, setSearchText] = useState(searchParams.get('ara') ?? '')
  const debouncedSearch = useDebouncedValue(searchText.trim())

  const updateParams = (changes: Record<string, string>) => {
    setSearchParams(
      (current) => {
        const next = new URLSearchParams(current)
        for (const [key, value] of Object.entries(changes)) {
          if (value) next.set(key, value)
          else next.delete(key)
        }
        // Filtre değişince ilk sayfaya dön (sayfa değişikliği hariç)
        if (!('sayfa' in changes)) next.delete('sayfa')
        return next
      },
      { replace: true },
    )
  }

  useEffect(() => {
    if (debouncedSearch !== (searchParams.get('ara') ?? '')) {
      updateParams({ ara: debouncedSearch })
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps -- yalnızca gecikmeli arama metni değişince
  }, [debouncedSearch])

  // Özel filtre koşulları (8.3): adres çubuğunda "k" anahtarıyla tekrarlanır
  const conditions = searchParams.getAll(conditionParam)
  const setConditions = (next: string[]) => {
    setSearchParams(
      (current) => {
        const params = new URLSearchParams(current)
        params.delete(conditionParam)
        for (const c of next) params.append(conditionParam, c)
        params.delete('sayfa')
        return params
      },
      { replace: true },
    )
  }

  const range = gpaRanges[gpaRange]
  const advanced = advancedParams(searchParams)
  // Danışman filtresi yalnızca bölüm başkanında (danışman zaten yalnızca kendi öğrencilerini görür)
  if (isAdvisor) advanced.advisorId = undefined
  // "GANO en az" (ör. 3,5) hazır aralıkla birlikte seçilirse büyük olan alt sınır geçerlidir
  const gpaMin = Math.max(range.min ?? 0, advanced.gpaMin ?? 0) || undefined
  const params: StudentListParams = {
    ...advanced,
    search: searchParams.get('ara') ?? undefined,
    classYear: classYear ? Number(classYear) : undefined,
    gpaMin,
    gpaMax: range.max,
    status: followUpFilters[followUpKey].value,
    obisStatus: obisStatusFilters[obisStatusKey].value,
    canGraduate: canGraduateFilters[canGraduateKey].value,
    conditions: conditions.length > 0 ? conditions : undefined,
    page,
    pageSize: PAGE_SIZE,
  }
  const query = useQuery({
    queryKey: ['students', params],
    queryFn: () => studentsApi.list(params),
    placeholderData: keepPreviousData,
  })

  const total = query.data?.totalCount
  const description =
    total === undefined ? undefined : isAdvisor ? `Danışmanlığınızdaki ${total} öğrenci` : `Bölümünüzdeki ${total} öğrenci`
  const hasAdvanced = advancedKeys.some((key) => searchParams.get(key)) || (!isAdvisor && Boolean(searchParams.get('danisman')))
  const filtered = Boolean(params.search || params.classYear || gpaRange || followUpKey || obisStatusKey || canGraduateKey || hasAdvanced || conditions.length > 0)
  const [showMore, setShowMore] = useState(hasAdvanced)

  // İl ve danışman adları (filtre seçenekleri ve etiketler için); danışman listesi yalnızca bölüm başkanında
  const provinces = useQuery({ queryKey: ['provinces'], queryFn: infoFormsApi.provinces, staleTime: Infinity, enabled: showMore || hasAdvanced })
  const advisors = useQuery({ queryKey: ['advisors'], queryFn: advisorAssignmentsApi.advisors, enabled: !isAdvisor })
  const provinceOptions = [{ value: '', label: 'Tümü' }, ...(provinces.data ?? []).map((p) => ({ value: String(p.code), label: p.name }))]
  const advisorOptions = [
    { value: '', label: 'Tümü' },
    ...(advisors.data?.items ?? []).map((a) => ({ value: String(a.id), label: `${a.title} ${a.firstName} ${a.lastName}` })),
  ]
  const chips = activeFilterChips(searchParams, {
    province: (code) => provinces.data?.find((p) => p.code === code)?.name,
    advisor: (id) => advisorOptions.find((o) => o.value === String(id))?.label,
  }).filter((chip) => !(isAdvisor && chip.key === 'danisman'))

  // Excel: ekrandaki filtrelerle aynı istek, sayfalama yok (satırlar listeyle aynı)
  const exportExcel = useMutation({
    mutationFn: () => studentsApi.exportExcel(params),
    onSuccess: (blob) => saveBlob(blob, `ogrenciler-${new Date().toISOString().slice(0, 10)}.xlsx`),
  })
  const [meetingExportOpen, setMeetingExportOpen] = useState(false)
  const [emailMode, setEmailMode] = useState<'all' | 'incomplete-form' | null>(null)
  const [gpaMinText, setGpaMinText] = useState(searchParams.get('ganoMin') ?? '')
  const [scoreText, setScoreText] = useState(searchParams.get('puan') ?? '')

  return (
    <>
      <PageHeader
        title={isAdvisor ? 'Öğrencilerim' : 'Öğrenciler'}
        description={description}
        actions={
          <div className={styles.headerActions}>
            {isAdvisor ? (
              <>
                <Button variant="secondary" onClick={() => setEmailMode('incomplete-form')} disabled={!total}>
                  <Mail size={16} aria-hidden="true" /> Formu eksik olanlara mail
                </Button>
                {/* Mail (8.7): ekrandaki filtrelere uyan tüm öğrencilere (yalnızca danışman) */}
                <Button variant="secondary" onClick={() => setEmailMode('all')} disabled={!total}>
                  <Mail size={16} aria-hidden="true" /> Mail gönder
                </Button>
              </>
            ) : null}
            <Button variant="secondary" onClick={() => setMeetingExportOpen(true)} disabled={!total}>
              <MessagesSquare size={16} aria-hidden="true" /> Görüşmeleri Excel'e aktar
            </Button>
            <Button variant="secondary" onClick={() => exportExcel.mutate()} loading={exportExcel.isPending} disabled={!total}>
              <Download size={16} aria-hidden="true" /> Excel'e aktar
            </Button>
          </div>
        }
      />
      {meetingExportOpen ? (
        // Görüşmeler (8.4): ekrandaki filtrelerle (hazır ve özel) aynı öğrenciler
        <MeetingNotesExportDialog
          scope={`Ekrandaki filtrelere uyan ${total ?? 0} öğrencinin görüşmeleri aktarılır.`}
          fileName="gorusmeler"
          download={(dates) => meetingNotesApi.exportForList(params, dates)}
          onClose={() => setMeetingExportOpen(false)}
        />
      ) : null}
      {emailMode ? (
        <ComposeEmailDialog
          recipients={{
            filters: emailMode === 'incomplete-form' ? { ...params, formIncomplete: true } : params,
          }}
          initialTemplateKey={emailMode === 'incomplete-form' ? 'builtin:bilgi-formu' : undefined}
          scope={
            emailMode === 'incomplete-form'
              ? 'Bilgi formunu henüz göndermeyen öğrenciler (mevcut filtrelere uyanlar)'
              : filtered
                ? `Ekrandaki filtrelere uyan ${total ?? 0} öğrenci`
                : `Danışmanlığınızdaki ${total ?? 0} öğrencinin tümü`
          }
          onClose={() => setEmailMode(null)}
        />
      ) : null}
      {exportExcel.isError ? (
        <div className={styles.notice}>
          <Alert>{errorText(exportExcel.error, 'Excel dosyası oluşturulamadı.')}</Alert>
        </div>
      ) : null}

      <section className={styles.filters} aria-label="Filtreler">
        <div className={styles.searchCell}>
          <SearchInput
            label="Ara"
            placeholder="Ad, soyad veya öğrenci no"
            value={searchText}
            onChange={(e) => setSearchText(e.target.value)}
          />
        </div>
        <Select label="Sınıf" options={classOptions} value={classYear} onChange={(e) => updateParams({ sinif: e.target.value })} />
        <Select
          label="Öğrenim durumu (OBS)"
          options={Object.entries(obisStatusFilters).map(([value, f]) => ({ value, label: f.label }))}
          value={obisStatusKey}
          onChange={(e) => updateParams({ ogrenimDurumu: e.target.value })}
        />
        <Select
          label="Mezun olabilir (OBS)"
          options={Object.entries(canGraduateFilters).map(([value, f]) => ({ value, label: f.label }))}
          value={canGraduateKey}
          onChange={(e) => updateParams({ mezunOlabilir: e.target.value })}
        />
        <Select
          label="GANO aralığı"
          options={Object.entries(gpaRanges).map(([value, r]) => ({ value, label: r.label }))}
          value={gpaRange}
          onChange={(e) => updateParams({ gano: e.target.value })}
        />
        <Select
          label="Takip"
          options={Object.entries(followUpFilters).map(([value, f]) => ({ value, label: f.label }))}
          value={followUpKey}
          onChange={(e) => updateParams({ durum: e.target.value })}
        />
        {isAdvisor ? null : (
          <Select label="Danışman" options={advisorOptions} value={searchParams.get('danisman') ?? ''} onChange={(e) => updateParams({ danisman: e.target.value })} />
        )}
        <div className={styles.moreToggle}>
          <button type="button" className={styles.linkButton} aria-expanded={showMore} aria-controls="daha-fazla-filtre" onClick={() => setShowMore(!showMore)}>
            {showMore ? 'Daha az filtre' : 'Daha fazla filtre'}
          </button>
        </div>

        {showMore ? (
          <div id="daha-fazla-filtre" className={styles.more} role="group" aria-label="Bilgi formu ve burs filtreleri">
            <Select
              label="Form durumu"
              options={Object.entries(formStatusFilters).map(([value, f]) => ({ value, label: f.label }))}
              value={searchParams.get('form') ?? ''}
              onChange={(e) => updateParams({ form: e.target.value })}
            />
            <Select label="Doğum yeri (il)" options={provinceOptions} value={searchParams.get('dogumIli') ?? ''} onChange={(e) => updateParams({ dogumIli: e.target.value })} />
            <Select label="Ailenin yaşadığı il" options={provinceOptions} value={searchParams.get('aileIli') ?? ''} onChange={(e) => updateParams({ aileIli: e.target.value })} />
            <Select
              label="Kan grubu"
              options={Object.entries(bloodTypeFilters).map(([value, f]) => ({ value, label: f.label }))}
              value={searchParams.get('kanGrubu') ?? ''}
              onChange={(e) => updateParams({ kanGrubu: e.target.value })}
            />
            <Select
              label="Burs"
              options={Object.entries(scholarshipFilters).map(([value, f]) => ({ value, label: f.label }))}
              value={searchParams.get('burs') ?? ''}
              onChange={(e) => updateParams({ burs: e.target.value })}
            />
            <Select
              label="Yemek bursu ihtiyacı"
              options={Object.entries(yesNoOptions).map(([value, f]) => ({ value, label: f.label }))}
              value={searchParams.get('yemekBursu') ?? ''}
              onChange={(e) => updateParams({ yemekBursu: e.target.value })}
            />
            <TextField
              label="GANO en az"
              inputMode="decimal"
              placeholder="ör. 3,50"
              value={gpaMinText}
              onChange={(e) => setGpaMinText(e.target.value)}
              onBlur={() => updateParams({ ganoMin: gpaMinText.trim() })}
              onKeyDown={(e) => e.key === 'Enter' && updateParams({ ganoMin: gpaMinText.trim() })}
            />
            <TextField
              label="Burs puanı en az"
              inputMode="numeric"
              placeholder="ör. 70"
              value={scoreText}
              onChange={(e) => setScoreText(e.target.value)}
              onBlur={() => updateParams({ puan: scoreText.trim() })}
              onKeyDown={(e) => e.key === 'Enter' && updateParams({ puan: scoreText.trim() })}
            />
            <div className={styles.checks}>
              <Checkbox
                label="Şehit/gazi yakını"
                checked={searchParams.get('sehitGazi') === flagValue}
                onChange={(e) => updateParams({ sehitGazi: e.target.checked ? flagValue : '' })}
              />
              <Checkbox
                label="Resmi (raporlu) engelli"
                checked={searchParams.get('resmiEngel') === flagValue}
                onChange={(e) => updateParams({ resmiEngel: e.target.checked ? flagValue : '' })}
              />
              <Checkbox
                label="Gayriresmi engelli (raporsuz sağlık sorunu)"
                checked={searchParams.get('gayriresmiEngel') === flagValue}
                onChange={(e) => updateParams({ gayriresmiEngel: e.target.checked ? flagValue : '' })}
              />
            </div>
          </div>
        ) : null}

        <CustomFilter conditions={conditions} onChange={setConditions} />
      </section>

      {chips.length > 0 ? (
        <ul className={styles.chips} aria-label="Seçili filtreler">
          {chips.map((chip) => (
            <li key={chip.key}>
              <button
                type="button"
                className={styles.chip}
                onClick={() => {
                  if (chip.key === 'ganoMin') setGpaMinText('')
                  if (chip.key === 'puan') setScoreText('')
                  updateParams({ [chip.key]: '' })
                }}
              >
                {chip.label}
                <X size={14} aria-hidden="true" />
                <span className="visually-hidden"> filtresini kaldır</span>
              </button>
            </li>
          ))}
        </ul>
      ) : null}

      <section className={styles.tableCard}>
        {query.isError ? (
          <div className={styles.message}>
            <Alert>{query.error instanceof ApiError ? query.error.message : 'Öğrenci listesi yüklenemedi.'}</Alert>
          </div>
        ) : query.isPending ? (
          <Spinner label="Öğrenciler yükleniyor" />
        ) : query.data.items.length === 0 ? (
          <p className={styles.message}>{filtered ? 'Aramanızla eşleşen öğrenci yok.' : 'Listelenecek öğrenci yok.'}</p>
        ) : (
          <>
            <div className={tableStyles.scroll}>
              <StudentTable rows={query.data.items} mode={mode} />
            </div>
            <Pagination
              page={query.data.page}
              pageSize={query.data.pageSize}
              totalCount={query.data.totalCount}
              itemLabel="öğrenci"
              onPageChange={(p) => updateParams({ sayfa: p > 1 ? String(p) : '' })}
            />
          </>
        )}
      </section>
    </>
  )
}

/**
 * Burs puanı: puan yalnızca gönderilmiş formdan hesaplanır (8.2); form gönderilmediyse "Form gönderilmedi", puan
 * hesaplanamıyorsa "—", ihtiyaç varsa rozet (renk tek başına anlam taşımaz).
 */
function ScoreCell({ student }: { student: StudentListItem }) {
  if (student.formStatus && student.formStatus !== 'Submitted') return <span className={styles.muted}>Form gönderilmedi</span>
  if (student.scholarshipScore === null || student.scholarshipScore === undefined) return <span className={styles.muted}>—</span>
  return (
    <span className={styles.badges}>
      <span className={tableStyles.numeric}>{student.scholarshipScore}</span>
      {student.needsMealScholarship ? <Badge tone="info">Yemek bursu</Badge> : null}
    </span>
  )
}

/**
 * Öğrenci tablosu: OBS sütunları (gri başlık) + danışmanlık kayıtları sütunları.
 * Bölüm başkanı görünümünde danışmanlık grubunda "Danışman" sütunu da vardır.
 */
function StudentTable({ rows, mode }: { rows: StudentListItem[]; mode: 'advisor' | 'department' }) {
  const [searchParams] = useSearchParams()
  const showAdvisor = mode === 'department'
  const detailBase = mode === 'advisor' ? '/ogrencilerim' : '/ogrenciler'
  return (
    <table className={tableStyles.table}>
      <thead>
        <tr className={tableStyles.groupHeader}>
          <th colSpan={6} className={tableStyles.groupObs} scope="colgroup">
            <span className={tableStyles.groupLabel}>
              <Lock size={13} aria-hidden="true" /> OBS'den gelen bilgiler
            </span>
          </th>
          <th colSpan={showAdvisor ? 6 : 5} className={`${tableStyles.groupAdvising} ${tableStyles.divider}`} scope="colgroup">
            Danışmanlık kayıtları
          </th>
        </tr>
        <tr>
          <th scope="col">Öğrenci no</th>
          <th scope="col">Ad soyad</th>
          <th scope="col">Sınıf</th>
          <th scope="col">Öğrenim durumu</th>
          <th scope="col">GANO</th>
          <th scope="col">AKTS</th>
          {showAdvisor ? (
            <th scope="col" className={tableStyles.divider}>
              Danışman
            </th>
          ) : null}
          <th scope="col" className={showAdvisor ? undefined : tableStyles.divider}>
            Takip
          </th>
          <th scope="col">Son görüşme</th>
          <th scope="col">Form</th>
          <th scope="col">Burs puanı</th>
          <th scope="col">
            <span className="visually-hidden">İşlem</span>
          </th>
        </tr>
      </thead>
      <tbody>
        {rows.map((student) => {
          // Eşik bölüm ayarından; hesap sunucuda yapılır
          const atRisk = student.gpaAtRisk === true
          return (
            <tr key={student.id}>
              <td className={tableStyles.numeric}>{student.studentNumber}</td>
              <td className={tableStyles.strong}>
                {student.firstName} {student.lastName}
              </td>
              <td>{student.classYear}</td>
              <td>
                <span className={styles.badges}>
                  <Badge tone={student.status === 'Active' ? 'success' : 'neutral'}>{studentStatusLabels[student.status]}</Badge>
                  {student.canGraduate ? <Badge tone="success">Mezun olabilir</Badge> : null}
                </span>
              </td>
              <td className={`${tableStyles.numeric} ${atRisk ? tableStyles.warningText : ''}`}>
                {formatGpa(student.gpa)}
                {atRisk ? <span className="visually-hidden"> (risk eşiğinin altında)</span> : null}
              </td>
              <td className={tableStyles.numeric}>
                {student.totalEcts ?? '—'} / {student.graduationEcts}
              </td>
              {showAdvisor ? (
                <td className={tableStyles.divider}>{student.advisorName ?? <span className={styles.muted}>Atanmamış</span>}</td>
              ) : null}
              <td className={showAdvisor ? undefined : tableStyles.divider}>
                {student.requiresAttention ? <Badge tone="warning">Dikkat</Badge> : <Badge tone="success">Normal</Badge>}
              </td>
              <td>
                {student.lastMeetingDate ? formatDate(student.lastMeetingDate) : <span className={styles.muted}>Görüşme yok</span>}
              </td>
              <td>{student.formStatus ? <FormStatusBadge status={student.formStatus} percent={student.formPercent} /> : null}</td>
              <td>
                <ScoreCell student={student} />
              </td>
              <td>
                {/* Liste filtreleri detay sayfasından listeye dönüşte korunur */}
                <Link to={`${detailBase}/${student.id}`} state={{ listSearch: searchParams.toString() }}>
                  Detay<span className="visually-hidden">: {student.firstName} {student.lastName}</span>
                </Link>
              </td>
            </tr>
          )
        })}
      </tbody>
    </table>
  )
}
