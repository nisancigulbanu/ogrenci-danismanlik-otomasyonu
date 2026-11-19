import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { Lock } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useSearchParams } from 'react-router'
import { advisorAssignmentsApi, type AssignmentStudentParams } from '../../api/advisorAssignments'
import { ApiError } from '../../api/client'
import type { AdvisorListItem, AssignAdvisorResult, AssignmentState, AssignmentStudent, AssignmentSummary } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Button } from '../../components/Button'
import { Checkbox } from '../../components/Checkbox'
import { PageHeader } from '../../components/PageHeader'
import { Pagination } from '../../components/Pagination'
import { SearchInput } from '../../components/SearchInput'
import { Select } from '../../components/Select'
import { Spinner } from '../../components/Spinner'
import tableStyles from '../../components/Table.module.css'
import { advisorFullName, assignmentSourceLabels, formatDate, studentStatusLabels } from '../../lib/format'
import { useDebouncedValue } from '../../lib/useDebouncedValue'
import { AssignAdvisorDialog, type SelectedStudent } from './AssignAdvisorDialog'
import styles from './AdvisorAssignmentPage.module.css'
import { AssignmentHistoryDialog } from './AssignmentHistoryDialog'

const PAGE_SIZE = 20

/** Adres çubuğundaki Türkçe değer → API'nin atama durumu filtresi. */
const stateFilters: Record<string, { label: string; state: AssignmentState }> = {
  '': { label: 'Tümü', state: 'All' },
  'danismani-yok': { label: 'Danışmanı yok', state: 'Unassigned' },
  'danismani-pasif': { label: 'Danışmanı pasif', state: 'InactiveAdvisor' },
  'obis-farkli': { label: "OBİS'ten farklı", state: 'ObisMismatch' },
}

const classOptions = [
  { value: '', label: 'Tümü' },
  ...[1, 2, 3, 4].map((year) => ({ value: String(year), label: `${year}. sınıf` })),
]

function toSelected(student: AssignmentStudent): SelectedStudent {
  return {
    id: student.id,
    name: `${student.firstName} ${student.lastName}`,
    studentNumber: student.studentNumber,
    currentAdvisorId: student.assignment?.advisorId ?? null,
  }
}

function headerDescription(summary: AssignmentSummary): string {
  const unassigned = summary.unassigned === 0 ? 'tüm öğrencilerin danışmanı var' : `${summary.unassigned} öğrencinin danışmanı yok`
  return `Bölümünüzdeki ${summary.totalStudents} öğrenci · ${unassigned}`
}

/**
 * Danışman atama ekranı (rapor F11, Senaryo 5; yalnızca bölüm yetkilisi). Tasarımı yok; öğrenci listesinin filtre ve tablo
 * yapısını izler. Öğrenciler sayfalar arasında seçilebilir; seçilenler tek seferde bir danışmana atanır.
 * Filtreler adres çubuğunda tutulur.
 */
export function AdvisorAssignmentPage() {
  const [searchParams, setSearchParams] = useSearchParams()
  const page = Math.max(1, Number(searchParams.get('sayfa')) || 1)
  const classYear = searchParams.get('sinif') ?? ''
  const advisorFilter = searchParams.get('danisman') ?? ''
  const stateKey = stateFilters[searchParams.get('durum') ?? ''] ? (searchParams.get('durum') ?? '') : ''
  const includeInactive = searchParams.get('pasif') === '1'

  const [searchText, setSearchText] = useState(searchParams.get('ara') ?? '')
  const debouncedSearch = useDebouncedValue(searchText.trim())

  // Seçim sayfa değişince korunur (Map: öğrenci Id → pencerede gösterilecek bilgi)
  const [selected, setSelected] = useState<Map<number, SelectedStudent>>(new Map())
  const [assignTarget, setAssignTarget] = useState<SelectedStudent[] | null>(null)
  const [historyStudentId, setHistoryStudentId] = useState<number | null>(null)
  const [successMessage, setSuccessMessage] = useState<string | null>(null)

  const updateParams = (changes: Record<string, string>) => {
    setSearchParams(
      (current) => {
        const next = new URLSearchParams(current)
        for (const [key, value] of Object.entries(changes)) {
          if (value) next.set(key, value)
          else next.delete(key)
        }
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

  const params: AssignmentStudentParams = {
    search: searchParams.get('ara') ?? undefined,
    classYear: classYear ? Number(classYear) : undefined,
    advisorId: advisorFilter ? Number(advisorFilter) : undefined,
    state: stateKey ? stateFilters[stateKey].state : undefined,
    includeInactive: includeInactive || undefined,
    page,
    pageSize: PAGE_SIZE,
  }
  const query = useQuery({
    queryKey: ['advisor-assignments', 'students', params],
    queryFn: () => advisorAssignmentsApi.students(params),
    placeholderData: keepPreviousData,
  })
  const advisorsQuery = useQuery({ queryKey: ['advisors'], queryFn: advisorAssignmentsApi.advisors })
  const advisors = advisorsQuery.data?.items ?? []

  const summary = query.data?.summary
  const pageRows = query.data?.items ?? []
  const selectableRows = pageRows.filter((s) => s.canAssign)
  const allOnPageSelected = selectableRows.length > 0 && selectableRows.every((s) => selected.has(s.id))

  const toggle = (student: AssignmentStudent) => {
    setSelected((current) => {
      const next = new Map(current)
      if (next.has(student.id)) next.delete(student.id)
      else next.set(student.id, toSelected(student))
      return next
    })
  }

  const togglePage = () => {
    setSelected((current) => {
      const next = new Map(current)
      for (const student of selectableRows) {
        if (allOnPageSelected) next.delete(student.id)
        else next.set(student.id, toSelected(student))
      }
      return next
    })
  }

  const onAssigned = (result: AssignAdvisorResult, advisor: AdvisorListItem) => {
    const unchanged = result.unchanged > 0 ? ` ${result.unchanged} öğrenci zaten bu danışmandaydı.` : ''
    setSuccessMessage(`Atama tamamlandı: ${result.assigned} öğrenci → ${advisorFullName(advisor)}.${unchanged}`)
    setSelected(new Map())
    setAssignTarget(null)
  }

  const advisorFilterOptions = [
    { value: '', label: 'Tümü' },
    ...advisors.map((a) => ({ value: String(a.id), label: a.isActive ? advisorFullName(a) : `${advisorFullName(a)} (pasif)` })),
  ]
  const hasFilters = Boolean(params.search || params.classYear || params.advisorId || params.state)

  return (
    <>
      <PageHeader title="Danışman atama" description={summary ? headerDescription(summary) : undefined} />

      {successMessage ? (
        <div className={styles.notice}>
          <Alert variant="info">{successMessage}</Alert>
        </div>
      ) : null}

      {summary && summary.obisMismatch > 0 && stateKey !== 'obis-farkli' ? (
        <div className={styles.notice}>
          <Alert>
            <span>
              OBİS ile uyuşmayan {summary.obisMismatch} atama var: bu öğrencilerin danışmanı elle değiştirilmiş, OBİS'te farklı danışman
              görünüyor.{' '}
            </span>
            <button type="button" className={styles.linkButton} onClick={() => updateParams({ durum: 'obis-farkli' })}>
              Göster
            </button>
          </Alert>
        </div>
      ) : null}
      {summary && summary.inactiveAdvisor > 0 && stateKey !== 'danismani-pasif' ? (
        <div className={styles.notice}>
          <Alert>
            <span>{summary.inactiveAdvisor} öğrencinin danışmanı OBİS'te pasif; yeni danışman atanmalı. </span>
            <button type="button" className={styles.linkButton} onClick={() => updateParams({ durum: 'danismani-pasif' })}>
              Göster
            </button>
          </Alert>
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
          label="Danışman"
          options={advisorFilterOptions}
          value={advisorFilter}
          onChange={(e) => updateParams({ danisman: e.target.value })}
        />
        <Select
          label="Atama durumu"
          options={Object.entries(stateFilters).map(([value, f]) => ({ value, label: f.label }))}
          value={stateKey}
          onChange={(e) => updateParams({ durum: e.target.value })}
        />
        <div className={styles.inactiveToggle}>
          <Checkbox
            label="Mezun ve pasif öğrencileri de göster"
            checked={includeInactive}
            onChange={(e) => updateParams({ pasif: e.target.checked ? '1' : '' })}
          />
        </div>
      </section>

      <section className={styles.tableCard}>
        <div className={styles.selectionBar} aria-live="polite">
          {selected.size > 0 ? (
            <>
              <span className={styles.selectionCount}>{selected.size} öğrenci seçildi</span>
              <div className={styles.selectionActions}>
                <Button type="button" variant="secondary" onClick={() => setSelected(new Map())}>
                  Seçimi temizle
                </Button>
                <Button type="button" onClick={() => setAssignTarget([...selected.values()])} disabled={advisorsQuery.isPending}>
                  Danışmana ata
                </Button>
              </div>
            </>
          ) : (
            <span className={styles.muted}>Toplu atama için öğrencileri seçin; seçim sayfalar arasında korunur.</span>
          )}
        </div>

        {query.isError ? (
          <div className={styles.message}>
            <Alert>{query.error instanceof ApiError ? query.error.message : 'Öğrenci listesi yüklenemedi.'}</Alert>
          </div>
        ) : query.isPending ? (
          <Spinner label="Öğrenciler yükleniyor" />
        ) : pageRows.length === 0 ? (
          <p className={styles.message}>{hasFilters ? 'Bu filtrelerle eşleşen öğrenci yok.' : 'Listelenecek öğrenci yok.'}</p>
        ) : (
          <>
            <div className={tableStyles.scroll}>
              <table className={tableStyles.table}>
                <thead>
                  <tr className={tableStyles.groupHeader}>
                    <th className={tableStyles.groupObs} aria-hidden="true" />
                    <th colSpan={4} className={tableStyles.groupObs} scope="colgroup">
                      <span className={tableStyles.groupLabel}>
                        <Lock size={13} aria-hidden="true" /> OBS'den gelen bilgiler
                      </span>
                    </th>
                    <th colSpan={4} className={`${tableStyles.groupAdvising} ${tableStyles.divider}`} scope="colgroup">
                      Danışman ataması
                    </th>
                  </tr>
                  <tr>
                    <th scope="col" className={styles.checkCell}>
                      <input
                        type="checkbox"
                        className={styles.check}
                        aria-label="Bu sayfadaki öğrencilerin tümünü seç"
                        checked={allOnPageSelected}
                        disabled={selectableRows.length === 0}
                        onChange={togglePage}
                      />
                    </th>
                    <th scope="col">Öğrenci no</th>
                    <th scope="col">Ad soyad</th>
                    <th scope="col">Sınıf</th>
                    <th scope="col">Öğrenim durumu</th>
                    <th scope="col" className={tableStyles.divider}>
                      Danışman
                    </th>
                    <th scope="col">Atama tarihi</th>
                    <th scope="col">Kaynak</th>
                    <th scope="col">
                      <span className="visually-hidden">İşlem</span>
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {pageRows.map((student) => (
                    <AssignmentRow
                      key={student.id}
                      student={student}
                      checked={selected.has(student.id)}
                      onToggle={() => toggle(student)}
                      onAssign={() => setAssignTarget([toSelected(student)])}
                      onHistory={() => setHistoryStudentId(student.id)}
                    />
                  ))}
                </tbody>
              </table>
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

      {assignTarget ? (
        <AssignAdvisorDialog
          students={assignTarget}
          advisors={advisors}
          onClose={() => setAssignTarget(null)}
          onAssigned={onAssigned}
        />
      ) : null}
      {historyStudentId !== null ? (
        <AssignmentHistoryDialog studentId={historyStudentId} onClose={() => setHistoryStudentId(null)} />
      ) : null}
    </>
  )
}

function AssignmentRow({
  student,
  checked,
  onToggle,
  onAssign,
  onHistory,
}: {
  student: AssignmentStudent
  checked: boolean
  onToggle: () => void
  onAssign: () => void
  onHistory: () => void
}) {
  const fullName = `${student.firstName} ${student.lastName}`
  const assignment = student.assignment
  return (
    <tr>
      <td className={styles.checkCell}>
        <input
          type="checkbox"
          className={styles.check}
          aria-label={`Seç: ${fullName}`}
          checked={checked}
          disabled={!student.canAssign}
          onChange={onToggle}
        />
      </td>
      <td className={tableStyles.numeric}>{student.studentNumber}</td>
      <td className={`${tableStyles.strong} ${styles.nowrap}`}>{fullName}</td>
      <td>{student.classYear}</td>
      <td>
        <Badge tone={student.status === 'Active' && student.isActive ? 'success' : 'neutral'}>
          {student.isActive ? studentStatusLabels[student.status] : "OBİS'te pasif"}
        </Badge>
      </td>
      <td className={tableStyles.divider}>
        {assignment ? (
          <div className={styles.advisorCell}>
            <span className={styles.advisorName}>
              {assignment.advisorName}
              {!assignment.advisorIsActive ? (
                <>
                  {' '}
                  <Badge tone="warning">Danışman pasif</Badge>
                </>
              ) : null}
            </span>
            {student.obisAdvisorName ? (
              <span className={styles.obisHint}>
                <Badge tone="warning">OBİS'ten farklı</Badge>
                <span>OBİS'te: {student.obisAdvisorName}</span>
              </span>
            ) : null}
          </div>
        ) : (
          <Badge tone="warning">Danışman yok</Badge>
        )}
      </td>
      <td className={`${tableStyles.numeric} ${styles.nowrap}`}>{assignment ? formatDate(assignment.startDate) : '—'}</td>
      <td>
        {assignment ? (
          <Badge tone={assignment.source === 'Manual' ? 'info' : 'neutral'}>{assignmentSourceLabels[assignment.source]}</Badge>
        ) : (
          '—'
        )}
      </td>
      <td>
        <div className={styles.rowActions}>
          {student.canAssign ? (
            <button type="button" className={styles.linkButton} onClick={onAssign}>
              {assignment ? 'Değiştir' : 'Ata'}
              <span className="visually-hidden">: {fullName}</span>
            </button>
          ) : null}
          <button type="button" className={styles.linkButton} onClick={onHistory}>
            Geçmiş<span className="visually-hidden">: {fullName}</span>
          </button>
        </div>
      </td>
    </tr>
  )
}
