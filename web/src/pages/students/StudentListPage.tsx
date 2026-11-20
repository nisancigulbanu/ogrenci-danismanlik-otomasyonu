import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { Lock } from 'lucide-react'
import { useEffect, useState } from 'react'
import { Link, useSearchParams } from 'react-router'
import { ApiError } from '../../api/client'
import { studentsApi, type StudentListParams } from '../../api/students'
import type { StudentListItem } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { PageHeader } from '../../components/PageHeader'
import { Pagination } from '../../components/Pagination'
import { SearchInput } from '../../components/SearchInput'
import { Select } from '../../components/Select'
import { Spinner } from '../../components/Spinner'
import tableStyles from '../../components/Table.module.css'
import { DEFAULT_GRADUATION_ECTS, formatDate, formatGpa, studentStatusLabels } from '../../lib/format'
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

/** "Durum" filtresi: adres çubuğundaki Türkçe değer → API değeri. */
const statusFilters: Record<string, { label: string; value?: 'attention' | 'normal' }> = {
  '': { label: 'Tümü' },
  dikkat: { label: 'Dikkat', value: 'attention' },
  normal: { label: 'Normal', value: 'normal' },
}

const classOptions = [
  { value: '', label: 'Tümü' },
  ...[1, 2, 3, 4].map((year) => ({ value: String(year), label: `${year}. sınıf` })),
]

/**
 * Öğrenci listesi (tasarım: "5 · Öğrenci listesi.png").
 * mode="advisor": danışmanın öğrencileri, OBS sütunları + detay bağlantısı.
 * mode="department": bölüm yetkilisi için temel liste (GANO/AKTS yok, detay yok; sunucu da bu bilgileri vermez).
 * Filtreler adres çubuğunda tutulur: geri dönünce kaybolmaz, bağlantı paylaşılabilir.
 */
export function StudentListPage({ mode }: { mode: 'advisor' | 'department' }) {
  const isAdvisor = mode === 'advisor'
  const [searchParams, setSearchParams] = useSearchParams()
  const page = Math.max(1, Number(searchParams.get('sayfa')) || 1)
  const classYear = searchParams.get('sinif') ?? ''
  const gpaRange = isAdvisor ? (searchParams.get('gano') ?? '') : ''
  const statusKey = isAdvisor && statusFilters[searchParams.get('durum') ?? ''] ? (searchParams.get('durum') ?? '') : ''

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

  const range = gpaRanges[gpaRange] ?? gpaRanges['']
  const params: StudentListParams = {
    search: searchParams.get('ara') ?? undefined,
    classYear: classYear ? Number(classYear) : undefined,
    gpaMin: range.min,
    gpaMax: range.max,
    status: statusFilters[statusKey].value,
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

  return (
    <>
      <PageHeader title={isAdvisor ? 'Öğrencilerim' : 'Öğrenciler'} description={description} />

      <section className={`${styles.filters} ${isAdvisor ? styles.advisorFilters : ''}`} aria-label="Filtreler">
        <div className={styles.searchCell}>
          <SearchInput
            label="Ara"
            placeholder="Ad, soyad veya öğrenci no"
            value={searchText}
            onChange={(e) => setSearchText(e.target.value)}
          />
        </div>
        <Select label="Sınıf" options={classOptions} value={classYear} onChange={(e) => updateParams({ sinif: e.target.value })} />
        {isAdvisor ? (
          <Select
            label="Durum"
            options={Object.entries(statusFilters).map(([value, f]) => ({ value, label: f.label }))}
            value={statusKey}
            onChange={(e) => updateParams({ durum: e.target.value })}
          />
        ) : null}
        {isAdvisor ? (
          <Select
            label="GANO aralığı"
            options={Object.entries(gpaRanges).map(([value, r]) => ({ value, label: r.label }))}
            value={gpaRange}
            onChange={(e) => updateParams({ gano: e.target.value })}
          />
        ) : null}
      </section>

      <section className={styles.tableCard}>
        {query.isError ? (
          <div className={styles.message}>
            <Alert>{query.error instanceof ApiError ? query.error.message : 'Öğrenci listesi yüklenemedi.'}</Alert>
          </div>
        ) : query.isPending ? (
          <Spinner label="Öğrenciler yükleniyor" />
        ) : query.data.items.length === 0 ? (
          <p className={styles.message}>
            {params.search || params.classYear || gpaRange || statusKey ? 'Aramanızla eşleşen öğrenci yok.' : 'Listelenecek öğrenci yok.'}
          </p>
        ) : (
          <>
            <div className={tableStyles.scroll}>
              {isAdvisor ? <AdvisorTable rows={query.data.items} /> : <DepartmentTable rows={query.data.items} />}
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

/** Danışman tablosu: OBS sütunları (gri başlık) + danışmanlık kayıtları sütunları. */
function AdvisorTable({ rows }: { rows: StudentListItem[] }) {
  const [searchParams] = useSearchParams()
  return (
    <table className={tableStyles.table}>
      <thead>
        <tr className={tableStyles.groupHeader}>
          <th colSpan={5} className={tableStyles.groupObs} scope="colgroup">
            <span className={tableStyles.groupLabel}>
              <Lock size={13} aria-hidden="true" /> OBS'den gelen bilgiler
            </span>
          </th>
          <th colSpan={3} className={`${tableStyles.groupAdvising} ${tableStyles.divider}`} scope="colgroup">
            Danışmanlık kayıtları
          </th>
        </tr>
        <tr>
          <th scope="col">Öğrenci no</th>
          <th scope="col">Ad soyad</th>
          <th scope="col">Sınıf</th>
          <th scope="col">GANO</th>
          <th scope="col">AKTS</th>
          <th scope="col" className={tableStyles.divider}>
            Durum
          </th>
          <th scope="col">Son görüşme</th>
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
                {student.status !== 'Active' ? (
                  <>
                    {' '}
                    <Badge>{studentStatusLabels[student.status]}</Badge>
                  </>
                ) : null}
              </td>
              <td>{student.classYear}</td>
              <td className={`${tableStyles.numeric} ${atRisk ? tableStyles.warningText : ''}`}>
                {formatGpa(student.gpa)}
                {atRisk ? <span className="visually-hidden"> (risk eşiğinin altında)</span> : null}
              </td>
              <td className={tableStyles.numeric}>
                {student.totalEcts ?? '—'} / {DEFAULT_GRADUATION_ECTS}
              </td>
              <td className={tableStyles.divider}>
                {student.requiresAttention ? <Badge tone="warning">Dikkat</Badge> : <Badge tone="success">Normal</Badge>}
              </td>
              <td>
                {student.lastMeetingDate ? formatDate(student.lastMeetingDate) : <span className={styles.muted}>Görüşme yok</span>}
              </td>
              <td>
                {/* Liste filtreleri detay sayfasından "Öğrencilerim"e dönüşte korunur */}
                <Link to={`/ogrencilerim/${student.id}`} state={{ listSearch: searchParams.toString() }}>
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

/** Bölüm yetkilisi tablosu: yalnızca temel bilgiler ve danışman. */
function DepartmentTable({ rows }: { rows: StudentListItem[] }) {
  return (
    <table className={tableStyles.table}>
      <thead>
        <tr>
          <th scope="col">Öğrenci no</th>
          <th scope="col">Ad soyad</th>
          <th scope="col">Sınıf</th>
          <th scope="col">Durum</th>
          <th scope="col">Danışman</th>
        </tr>
      </thead>
      <tbody>
        {rows.map((student) => (
          <tr key={student.id}>
            <td className={tableStyles.numeric}>{student.studentNumber}</td>
            <td className={tableStyles.strong}>
              {student.firstName} {student.lastName}
            </td>
            <td>{student.classYear}</td>
            <td>
              <Badge tone={student.status === 'Active' ? 'success' : 'neutral'}>{studentStatusLabels[student.status]}</Badge>
            </td>
            <td>{student.advisorName ?? <span className={styles.muted}>Atanmamış</span>}</td>
          </tr>
        ))}
      </tbody>
    </table>
  )
}
