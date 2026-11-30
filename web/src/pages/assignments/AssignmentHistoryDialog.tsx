import { ApiError } from '../../api/client'
import type { AssignmentHistory } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Dialog } from '../../components/Dialog'
import { Spinner } from '../../components/Spinner'
import { assignmentSourceLabels, formatDate } from '../../lib/format'
import styles from './AssignmentHistoryDialog.module.css'
import { useAssignmentHistory } from './useAssignmentHistory'

/** Öğrencinin danışman atama geçmişi (rapor F11: değişiklik geçmişi tutulur). Aktif atama en üstte. */
export function AssignmentHistoryDialog({ studentId, onClose }: { studentId: number; onClose: () => void }) {
  const query = useAssignmentHistory(studentId)
  const title = query.data ? `Atama geçmişi · ${query.data.fullName}` : 'Atama geçmişi'

  return (
    <Dialog title={title} onClose={onClose} size="small">
      <AssignmentHistoryContent query={query} />
    </Dialog>
  )
}

/** Yükleniyor / hata / boş / liste durumları. */
export function AssignmentHistoryContent({ query }: { query: ReturnType<typeof useAssignmentHistory> }) {
  if (query.isError) {
    return <Alert>{query.error instanceof ApiError ? query.error.message : 'Atama geçmişi yüklenemedi.'}</Alert>
  }
  if (query.isPending) {
    return <Spinner label="Atama geçmişi yükleniyor" />
  }
  return <AssignmentHistoryList history={query.data} />
}

function AssignmentHistoryList({ history }: { history: AssignmentHistory }) {
  if (history.items.length === 0) {
    return <p className={styles.empty}>Bu öğrenciye henüz danışman atanmamış.</p>
  }
  return (
    <ol className={styles.list}>
      {history.items.map((item) => (
        <li key={item.id} className={`${styles.item} ${item.isActive ? styles.active : ''}`}>
          <div className={styles.heading}>
            <span className={styles.name}>{item.advisorName}</span>
            {item.isActive ? <Badge tone="success">Aktif</Badge> : null}
            <Badge tone={item.source === 'Manual' ? 'info' : 'neutral'}>{assignmentSourceLabels[item.source]}</Badge>
          </div>
          <p className={styles.dates}>
            {formatDate(item.startDate)} – {item.endDate ? formatDate(item.endDate) : 'devam ediyor'}
          </p>
          {item.note ? <p className={styles.note}>{item.note}</p> : null}
        </li>
      ))}
    </ol>
  )
}
