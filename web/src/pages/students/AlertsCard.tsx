import { useQuery } from '@tanstack/react-query'
import { AlertTriangle, Flag } from 'lucide-react'
import { alertsApi } from '../../api/alerts'
import { ApiError } from '../../api/client'
import type { StudentAlerts } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Card } from '../../components/Card'
import { Spinner } from '../../components/Spinner'
import { describeAlert } from '../../lib/alerts'
import { formatDate, formatLocalDate } from '../../lib/format'
import styles from './AlertsCard.module.css'

/**
 * Öğrenci detayındaki "Uyarılar" kartı (tasarım: öğrenci detay, sağ sütun). Yalnızca danışmana görünür.
 * Görüşülmüş uyarılar koşul sürdükçe "görüşüldü" etiketiyle kalır; en son notta takip işareti varsa "Takipte" gösterilir.
 */
export function AlertsCard({ studentId }: { studentId: number }) {
  const query = useQuery({ queryKey: ['alerts', studentId], queryFn: () => alertsApi.forStudent(studentId) })

  return (
    <Card title="Uyarılar">
      {query.isError ? (
        <Alert>{query.error instanceof ApiError ? query.error.message : 'Uyarılar yüklenemedi.'}</Alert>
      ) : query.isPending ? (
        <Spinner label="Uyarılar yükleniyor" />
      ) : (
        <AlertList data={query.data} />
      )}
      <p className={styles.note}>Uyarılar OBS verisinden sistem kurallarıyla üretilir. Eşikler bölüm ayarlarından değiştirilebilir.</p>
    </Card>
  )
}

function AlertList({ data }: { data: StudentAlerts }) {
  if (data.items.length === 0 && !data.followUp) {
    return <p className={styles.empty}>Uyarı yok.</p>
  }
  return (
    <ul className={styles.list}>
      {data.items.map((alert) => {
        const { title, detail } = describeAlert(alert, data.gpaThreshold)
        const discussed = alert.discussedAt
          ? ` · görüşüldü (${alert.discussedMeetingDate ? formatDate(alert.discussedMeetingDate) : formatLocalDate(alert.discussedAt)})`
          : ''
        return (
          <li key={alert.id} className={styles.item}>
            <AlertTriangle size={18} aria-hidden="true" className={styles.icon} />
            <div>
              <p className={styles.title}>{title}</p>
              <p className={styles.detail}>
                {detail} · {formatLocalDate(alert.createdAt)}
                {discussed}
              </p>
            </div>
          </li>
        )
      })}
      {data.followUp ? (
        <li className={`${styles.item} ${styles.followUp}`}>
          <Flag size={18} aria-hidden="true" className={styles.icon} />
          <div>
            <p className={styles.title}>Takipte</p>
            <p className={styles.detail}>
              {formatDate(data.followUp.meetingDate)} görüşmesinde takip işareti konuldu
              {data.followUp.nextMeetingDate ? ` · sonraki görüşme ${formatDate(data.followUp.nextMeetingDate)}` : ''}
            </p>
            {/* 8.1: takip nedeni; 8.1'den önce işaretlenmiş notlarda yoktur */}
            <p className={styles.detail}>Neden: {data.followUp.followUpReason ?? 'Belirtilmemiş'}</p>
          </div>
        </li>
      ) : null}
    </ul>
  )
}
