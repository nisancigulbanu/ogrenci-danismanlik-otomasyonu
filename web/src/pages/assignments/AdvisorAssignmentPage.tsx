import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { Lock } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useSearchParams } from 'react-router'
import { advisorAssignmentsApi, type AssignmentStudentParams } from '../../api/advisorAssignments'
import { ApiError } from '../../api/client'
import type { AssignmentState, AssignmentStudent, AssignmentSummary } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Checkbox } from '../../components/Checkbox'
import { PageHeader } from '../../components/PageHeader'
import { Pagination } from '../../components/Pagination'
import { SearchInput } from '../../components/SearchInput'
import { Select } from '../../components/Select'
import { Spinner } from '../../components/Spinner'
import tableStyles from '../../components/Table.module.css'
import { advisorFullName, formatDate, studentStatusLabels } from '../../lib/format'
import { useDebouncedValue } from '../../lib/useDebouncedValue'
import styles from './AdvisorAssignmentPage.module.css'
import { AssignmentHistoryDialog } from './AssignmentHistoryDialog'

const PAGE_SIZE = 20

/** Adres çubuğundaki Türkçe değer → API'nin atama durumu filtresi. */
const stateFilters: Record<string, { label: string; state: AssignmentState }> = {
  '': { label: 'Tümü', state: 'All' },
  'danismani-yok': { label: 'Danışmanı yok', state: 'Unassigned' },
  'danismani-pasif': { label: 'Danışmanı pasif', state: 'InactiveAdvisor' },
}

const classOptions = [
  { value: '', label: 'Tümü' },
  ...[1, 2, 3, 4].map((year) => ({ value: String(year), label: `${year}. sınıf` })),
]

function headerDescription(summary: AssignmentSummary): string {
  const unassigned = summary.unassigned === 0 ? 'tüm öğrencilerin danışmanı var' : `${summary.unassigned} öğrencinin danışmanı yok`
  return `Bölümünüzdeki ${summary.totalStudents} öğrenci · ${unassigned}`
}

/**
 * Danışman atamaları, salt okunur (yalnızca bölüm yetkilisi; 6.2). Atamalar yalnızca OBİS'ten gelir ve gece
 * senkronizasyonuyla güncellenir; bu ekrandan atama yapılmaz (hocanın kararı, rapordaki F11'den sapma).
 * Bölüm başkanı öğrencilerin danışmanlarını, danışmanı olmayan ya da danışmanı pasif öğrencileri ve atama geçmişini görür.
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
  const [historyStudentId, setHistoryStudentId] = useState<number | null>(null)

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

  const advisorFilterOptions = [
    { value: '', label: 'Tümü' },
    ...advisors.map((a) => ({ value: String(a.id), label: a.isActive ? advisorFullName(a) : `${advisorFullName(a)} (pasif)` })),
  ]
  const hasFilters = Boolean(params.search || params.classYear || params.advisorId || params.state)

  return (
    <>
      <PageHeader title="Danışman atamaları" description={summary ? headerDescription(summary) : undefined} />

      <div className={styles.notice}>
        <Alert variant="info">
          Danışman atamaları OBİS'ten gelir ve her gece güncellenir; bu ekrandan atama yapılmaz. Bir öğrencinin danışmanı
          değişecekse değişiklik OBİS'te yapılır.
        </Alert>
      </div>

      {summary && summary.inactiveAdvisor > 0 && stateKey !== 'danismani-pasif' ? (
        <div className={styles.notice}>
          <Alert>
            <span>{summary.inactiveAdvisor} öğrencinin danışmanı OBİS'te pasif; OBİS'te yeni danışman atanmalı. </span>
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
                    <th colSpan={6} className={tableStyles.groupObs} scope="colgroup">
                      <span className={tableStyles.groupLabel}>
                        <Lock size={13} aria-hidden="true" /> OBS'den gelen bilgiler
                      </span>
                    </th>
                    <th className={`${tableStyles.groupAdvising} ${tableStyles.divider}`} aria-hidden="true" />
                  </tr>
                  <tr>
                    <th scope="col">Öğrenci no</th>
                    <th scope="col">Ad soyad</th>
                    <th scope="col">Sınıf</th>
                    <th scope="col">Öğrenim durumu</th>
                    <th scope="col">Danışman</th>
                    <th scope="col">Atama tarihi</th>
                    <th scope="col" className={tableStyles.divider}>
                      <span className="visually-hidden">İşlem</span>
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {pageRows.map((student) => (
                    <AssignmentRow key={student.id} student={student} onHistory={() => setHistoryStudentId(student.id)} />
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

      {historyStudentId !== null ? (
        <AssignmentHistoryDialog studentId={historyStudentId} onClose={() => setHistoryStudentId(null)} />
      ) : null}
    </>
  )
}

function AssignmentRow({ student, onHistory }: { student: AssignmentStudent; onHistory: () => void }) {
  const fullName = `${student.firstName} ${student.lastName}`
  const assignment = student.assignment
  return (
    <tr>
      <td className={tableStyles.numeric}>{student.studentNumber}</td>
      <td className={`${tableStyles.strong} ${styles.nowrap}`}>{fullName}</td>
      <td>{student.classYear}</td>
      <td>
        <Badge tone={student.status === 'Active' && student.isActive ? 'success' : 'neutral'}>
          {student.isActive ? studentStatusLabels[student.status] : "OBİS'te pasif"}
        </Badge>
      </td>
      <td>
        {assignment ? (
          <span className={styles.advisorName}>
            {assignment.advisorName}
            {!assignment.advisorIsActive ? (
              <>
                {' '}
                <Badge tone="warning">Danışman pasif</Badge>
              </>
            ) : null}
          </span>
        ) : (
          <Badge tone="warning">Danışman yok</Badge>
        )}
      </td>
      <td className={`${tableStyles.numeric} ${styles.nowrap}`}>{assignment ? formatDate(assignment.startDate) : '—'}</td>
      <td className={tableStyles.divider}>
        <button type="button" className={styles.linkButton} onClick={onHistory}>
          Geçmiş<span className="visually-hidden">: {fullName}</span>
        </button>
      </td>
    </tr>
  )
}
