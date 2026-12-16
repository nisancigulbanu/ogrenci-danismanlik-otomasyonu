import { useQuery } from '@tanstack/react-query'
import { Lock } from 'lucide-react'
import { useEffect, useState } from 'react'
import { Link, useSearchParams } from 'react-router'
import { archiveApi } from '../../api/archive'
import type { ArchivedStudentItem, StudentStatus } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Card } from '../../components/Card'
import { PageHeader } from '../../components/PageHeader'
import { Pagination } from '../../components/Pagination'
import { SearchInput } from '../../components/SearchInput'
import { Select } from '../../components/Select'
import { Spinner } from '../../components/Spinner'
import tableStyles from '../../components/Table.module.css'
import { formatDate, formatGpa, studentStatusLabels } from '../../lib/format'
import { useDebouncedValue } from '../../lib/useDebouncedValue'
import { errorText } from '../appointments/useAppointmentMutation'
import { ArchiveCard } from '../documents/ArchiveCard'
import styles from './Archive.module.css'

export type ArchiveMode = 'advisor' | 'department'

/** Arşivdeki durumlar (bölümle kaydı bitenler); adres çubuğunda Türkçe değer. */
const statusFilters: Record<string, { label: string; value?: StudentStatus }> = {
  '': { label: 'Tümü' },
  mezun: { label: studentStatusLabels.Graduated, value: 'Graduated' },
  'kaydi-silinmis': { label: studentStatusLabels.Withdrawn, value: 'Withdrawn' },
  'yatay-gecis': { label: studentStatusLabels.TransferredOut, value: 'TransferredOut' },
}

/** Arşivdeki öğrencinin durum rozeti: OBİS'ten kalkmışsa bunu da söyler. */
export function ArchiveStatusBadge({ student }: { student: Pick<ArchivedStudentItem, 'status' | 'removedFromObis'> }) {
  return (
    <span className={styles.badges}>
      <Badge tone="neutral">{studentStatusLabels[student.status]}</Badge>
      {student.removedFromObis ? <Badge tone="neutral">OBİS'te kayıt yok</Badge> : null}
    </span>
  )
}

/**
 * Arşiv (Salı revizyonu, madde 2). Mezun olan ya da kaydı silinen öğrenciler ana listeden çıkıp buraya düşer (OBİS'teki
 * durumdan otomatik). Danışman kendi eski öğrencilerini, bölüm başkanı bölümün tümünü ZIP indirmeden salt okunur görür.
 * Eski "Arşivi ZIP olarak indir" kartı burada "Resmi yedek indir" olarak durur.
 */
export function ArchivePage({ mode }: { mode: ArchiveMode }) {
  const [searchParams, setSearchParams] = useSearchParams()
  const search = searchParams.get('ara') ?? ''
  const statusKey = statusFilters[searchParams.get('durum') ?? ''] ? (searchParams.get('durum') ?? '') : ''
  const page = Number(searchParams.get('sayfa') ?? '1') || 1
  const [searchText, setSearchText] = useState(search)

  // Arama kutusu anında güncellenir, istek 300 ms bekledikten sonra gider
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
    if (debouncedSearch !== search) {
      updateParams({ ara: debouncedSearch })
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps -- yalnızca gecikmeli arama metni değişince
  }, [debouncedSearch])

  const query = useQuery({
    queryKey: ['archive', 'students', search, statusKey, page],
    queryFn: () => archiveApi.students({ search, status: statusFilters[statusKey].value, page }),
  })
  const detailBase = mode === 'advisor' ? '/arsiv' : '/bolum-arsivi'

  return (
    <>
      <PageHeader
        title="Arşiv"
        description={
          mode === 'advisor'
            ? 'Danışmanlığını yaptığınız, mezun olan ya da kaydı silinen öğrenciler. Kayıtlar salt okunurdur.'
            : 'Bölümünüzde mezun olan ya da kaydı silinen tüm öğrenciler. Kayıtlar salt okunurdur.'
        }
      />
      <div className={styles.page}>
        <Card className={styles.tableCard}>
          <section className={styles.filters} aria-label="Filtreler">
            <SearchInput label="Ara" placeholder="Ad, soyad veya öğrenci no" value={searchText} onChange={(e) => setSearchText(e.target.value)} />
            <Select
              label="Durum (OBS)"
              options={Object.entries(statusFilters).map(([value, f]) => ({ value, label: f.label }))}
              value={statusKey}
              onChange={(e) => updateParams({ durum: e.target.value })}
            />
          </section>
          {query.isError ? (
            <Alert>{errorText(query.error, 'Arşiv yüklenemedi.')}</Alert>
          ) : query.isPending ? (
            <Spinner label="Arşiv yükleniyor" />
          ) : query.data.items.length === 0 ? (
            <p className={styles.message}>
              {search || statusKey ? 'Aramanızla eşleşen öğrenci yok.' : 'Arşivde öğrenci yok. Mezun olan ya da kaydı silinen öğrenciler buraya düşer.'}
            </p>
          ) : (
            <>
              <div className={tableStyles.scroll}>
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
                      <th scope="col">Durum</th>
                      <th scope="col">GANO</th>
                      <th scope="col" className={tableStyles.divider}>
                        {mode === 'advisor' ? 'Danışmanlık' : 'Son danışman'}
                      </th>
                      <th scope="col">Danışmanlık bitişi</th>
                      <th scope="col">
                        <span className="visually-hidden">İşlem</span>
                      </th>
                    </tr>
                  </thead>
                  <tbody>
                    {query.data.items.map((student) => (
                      <tr key={student.id}>
                        <td className={tableStyles.numeric}>{student.studentNumber}</td>
                        <td className={tableStyles.strong}>{student.fullName}</td>
                        <td>{student.classYear}</td>
                        <td>
                          <ArchiveStatusBadge student={student} />
                        </td>
                        <td className={tableStyles.numeric}>{formatGpa(student.gpa)}</td>
                        <td className={tableStyles.divider}>
                          {mode === 'advisor' ? 'Eski öğrencim' : (student.lastAdvisorName ?? <span className={styles.muted}>Atanmamış</span>)}
                        </td>
                        <td>{student.leftOn ? formatDate(student.leftOn) : <span className={styles.muted}>—</span>}</td>
                        <td>
                          <Link to={`${detailBase}/${student.id}`} className={styles.link} aria-label={`${student.fullName} kaydını görüntüle`}>
                            Görüntüle
                          </Link>
                        </td>
                      </tr>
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
        </Card>
        <ArchiveCard mode={mode} />
      </div>
    </>
  )
}
