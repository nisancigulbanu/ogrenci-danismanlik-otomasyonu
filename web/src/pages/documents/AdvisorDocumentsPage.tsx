import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router'
import { documentsApi } from '../../api/documents'
import type { DocumentItem, DocumentView } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Card } from '../../components/Card'
import { PageHeader } from '../../components/PageHeader'
import { Pagination } from '../../components/Pagination'
import { Spinner } from '../../components/Spinner'
import tableStyles from '../../components/Table.module.css'
import { documentTypeLabels } from '../../lib/documents'
import { formatLocalDate } from '../../lib/format'
import { errorText } from '../appointments/useAppointmentMutation'
import { CorrectionDialog, DocumentFileButtons, DocumentFileName, DocumentStatusCell, ReviewButtons } from './DocumentParts'
import styles from './Documents.module.css'

const PAGE_SIZE = 10

/**
 * Danışmanın belge ekranı (rapor F10). Liste sunucuda, yalnızca danışmanın aktif öğrencileriyle hesaplanır; önceki danışman
 * döneminde yüklenen belgeler de görünür. Düğmeleri sunucunun canReview bayrağı belirler.
 */
export function AdvisorDocumentsPage() {
  return (
    <>
      <PageHeader title="Belgeler" description="Öğrencilerinizin ilettiği belgeleri inceleyin." />
      <div className={styles.sections}>
        <DocumentsTable title="İncelenecek belgeler" view="Pending" empty="İncelenmeyi bekleyen belge yok." />
        <DocumentsTable title="İncelenmiş belgeler" view="Reviewed" empty="Henüz incelenmiş belge yok." />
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
}: {
  title: string
  view: DocumentView
  empty: string
  /** Verilirse yalnızca bu öğrencinin belgeleri (öğrenci detayı); öğrenci sütunu gizlenir. */
  studentId?: number
}) {
  const [page, setPage] = useState(1)
  const [correcting, setCorrecting] = useState<DocumentItem | null>(null)
  const query = useQuery({
    queryKey: ['documents', view, page, studentId ?? 'all'],
    queryFn: () => documentsApi.list(view, page, PAGE_SIZE, studentId),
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
                  <th scope="col">Tür</th>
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
                    <td>{documentTypeLabels[item.type]}</td>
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
