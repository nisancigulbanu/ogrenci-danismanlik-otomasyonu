import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router'
import { documentCategoriesApi, documentsApi, type DocumentListFilter } from '../../api/documents'
import type { DocumentItem, DocumentView } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Card } from '../../components/Card'
import { PageHeader } from '../../components/PageHeader'
import { Pagination } from '../../components/Pagination'
import { Select } from '../../components/Select'
import { Spinner } from '../../components/Spinner'
import tableStyles from '../../components/Table.module.css'
import { documentLabel } from '../../lib/documents'
import { formatLocalDate } from '../../lib/format'
import { errorText } from '../appointments/useAppointmentMutation'
import { DocumentCategoriesCard } from './DocumentCategories'
import { CorrectionDialog, DocumentFileButtons, DocumentFileName, DocumentStatusCell, ReviewButtons } from './DocumentParts'
import { ArchiveTermSelect, DocumentTabs, type DocumentTab } from './DocumentTabs'
import styles from './Documents.module.css'

const PAGE_SIZE = 10

/**
 * Danışmanın belge ekranı (rapor F10, 8.6). Üstte danışmanın açtığı belge kategorileri; altta bu dönemin belgeleri
 * (geçmiş dönemden kalan bekleyen ve düzeltme beklenen belgeler dahil) ve arşiv. Liste sunucuda, yalnızca danışmanın
 * aktif öğrencileriyle hesaplanır; düğmeleri sunucunun canReview bayrağı belirler.
 */
export function AdvisorDocumentsPage() {
  const [tab, setTab] = useState<DocumentTab>('current')
  const [category, setCategory] = useState('')
  const [archiveTerm, setArchiveTerm] = useState('')
  const categories = useQuery({ queryKey: ['document-categories'], queryFn: documentCategoriesApi.list })

  const categoryFilter: DocumentListFilter =
    category === 'Other' ? { type: 'Other' } : category ? { categoryId: Number(category) } : {}
  const [academicYear, season] = archiveTerm.split('|')
  const archiveFilter: DocumentListFilter = archiveTerm
    ? { scope: 'Archive', academicYear, season: season as DocumentListFilter['season'] }
    : { scope: 'Archive' }

  return (
    <>
      <PageHeader title="Belgeler" description="Belge isteyin ve öğrencilerinizin ilettiği belgeleri inceleyin." />
      <div className={styles.sections}>
        <DocumentCategoriesCard
          onShowDocuments={(c) => {
            setTab('current')
            setCategory(String(c.id))
          }}
        />
        <DocumentTabs value={tab} onChange={setTab} />
        {tab === 'current' ? (
          <>
            <div className={styles.filterRow}>
              <Select
                label="Kategori"
                value={category}
                onChange={(e) => setCategory(e.target.value)}
                options={[
                  { value: '', label: 'Tüm belgeler' },
                  ...(categories.data ?? []).map((c) => ({ value: String(c.id), label: c.name })),
                  { value: 'Other', label: 'Diğer' },
                ]}
              />
            </div>
            <DocumentsTable
              key={`pending-${category}`}
              title="İncelenecek belgeler"
              view="Pending"
              empty="İncelenmeyi bekleyen belge yok."
              filter={{ scope: 'Current', ...categoryFilter }}
            />
            <DocumentsTable
              key={`reviewed-${category}`}
              title="İncelenmiş belgeler"
              view="Reviewed"
              empty="Bu dönem incelenmiş belge yok."
              filter={{ scope: 'Current', ...categoryFilter }}
            />
          </>
        ) : (
          <>
            <ArchiveTermSelect value={archiveTerm} onChange={setArchiveTerm} />
            <DocumentsTable
              key={`archive-${archiveTerm}`}
              title="Arşivdeki belgeler"
              view="All"
              empty="Arşivde belge yok. Geçmiş dönemlerin incelenmiş belgeleri burada salt okunur görünür."
              filter={archiveFilter}
            />
          </>
        )}
      </div>
    </>
  )
}

/** Öğrencinin belge tablosu; danışman sayfasında ve öğrenci detayındaki kartta kullanılır. */
export function DocumentsTable({
  title,
  view,
  empty,
  studentId,
  filter,
}: {
  title: string
  view: DocumentView
  empty: string
  /** Verilirse yalnızca bu öğrencinin belgeleri (öğrenci detayı); öğrenci sütunu gizlenir. */
  studentId?: number
  /** Kapsam (bu dönem / arşiv), kategori ya da tür süzgeci */
  filter?: DocumentListFilter
}) {
  const [page, setPage] = useState(1)
  const [correcting, setCorrecting] = useState<DocumentItem | null>(null)
  const query = useQuery({
    queryKey: ['documents', view, page, studentId ?? 'all', filter ?? {}],
    queryFn: () => documentsApi.list(view, page, PAGE_SIZE, studentId, filter),
  })

  return (
    <Card title={title}>
      {query.isError ? (
        <Alert>{errorText(query.error, 'Belgeler yüklenemedi.')}</Alert>
      ) : query.isPending ? (
        <Spinner label={`${title} yükleniyor`} />
      ) : query.data.items.length === 0 ? (
        <p className={styles.empty}>{empty}</p>
      ) : (
        <>
          <div className={tableStyles.scroll}>
            <table className={tableStyles.table}>
              <thead>
                <tr>
                  {studentId ? null : <th scope="col">Öğrenci</th>}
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
                {query.data.items.map((item) => (
                  <tr key={item.id}>
                    {studentId ? null : (
                      <td className={styles.nowrap}>
                        <Link to={`/ogrencilerim/${item.studentId}`} className={styles.studentLink}>
                          {item.studentFirstName} {item.studentLastName}
                        </Link>
                        <div className={styles.cellNote}>{item.studentNumber}</div>
                      </td>
                    )}
                    <td className={styles.fileColumn}>
                      <DocumentFileName item={item} />
                      <div className={styles.fileLinks}>
                        <DocumentFileButtons item={item} showView />
                      </div>
                    </td>
                    <td>
                      {documentLabel(item)}
                      {item.isArchived ? <div className={styles.cellNote}>Arşiv</div> : null}
                    </td>
                    <td className={styles.nowrap}>{formatLocalDate(item.uploadedAt)}</td>
                    <td className={styles.statusColumn}>
                      <DocumentStatusCell item={item} />
                    </td>
                    <td>
                      <div className={`${styles.rowActions} ${styles.reviewActions}`}>
                        <ReviewButtons item={item} onRequestCorrection={() => setCorrecting(item)} />
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {query.data.totalCount > PAGE_SIZE ? (
            <Pagination page={page} pageSize={PAGE_SIZE} totalCount={query.data.totalCount} itemLabel="belge" onPageChange={setPage} />
          ) : null}
        </>
      )}
      {correcting ? <CorrectionDialog item={correcting} onClose={() => setCorrecting(null)} /> : null}
    </Card>
  )
}
