import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router'
import { appointmentsApi } from '../../api/appointments'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Card } from '../../components/Card'
import { Pagination } from '../../components/Pagination'
import { Spinner } from '../../components/Spinner'
import tableStyles from '../../components/Table.module.css'
import { appointmentBadge, formatAppointmentDateTime, newNotePath } from '../../lib/appointments'
import { meetingTopicLabels, meetingTypeLabels } from '../../lib/format'
import { AppointmentDateFilter } from '../appointments/AppointmentDateFilter'
import { useAppointmentDateFilter } from '../appointments/useAppointmentDateFilter'
import styles from '../appointments/Appointments.module.css'
import { errorText } from '../appointments/useAppointmentMutation'

const PAGE_SIZE = 5

/**
 * Öğrenci detayındaki randevular (danışman). Yalnızca bu danışmanla olan randevular gelir (yetki sunucuda); en yeni önce.
 * Onay, öneri ve sonuç işaretleme Randevular ekranındadır; tamamlanan randevudan görüşme notu buradan da yazılabilir.
 * readOnly (bölüm başkanı): öğrencinin tüm randevuları, işlem bağlantısı olmadan.
 * Tarih filtresi (Tümü / Son 7 gün / Son 30 gün / Tarih aralığı) sunucuda uygulanır; sayfalama ve toplam sayı doğru kalır.
 */
export function StudentAppointmentsCard({ studentId, readOnly = false }: { studentId: number; readOnly?: boolean }) {
  const [page, setPage] = useState(1)
  // Filtre değişince ilk sayfaya dönülür
  const filter = useAppointmentDateFilter(() => setPage(1))
  // Anahtar 'appointments' ile başlar: randevu işlemleri (useAppointmentMutation) bu listeyi de yeniler
  const query = useQuery({
    queryKey: ['appointments', 'All', page, studentId, ...filter.queryKey],
    queryFn: () => appointmentsApi.list('All', page, PAGE_SIZE, studentId, filter.range),
    enabled: !filter.rangeError,
  })

  return (
    <Card
      title="Randevular"
      actions={readOnly ? undefined : <Link to="/randevular" className={styles.textLink}>Randevular ekranı</Link>}
    >
      <AppointmentDateFilter filter={filter} />

      {filter.rangeError ? null : query.isError ? (
        <Alert>{errorText(query.error, 'Randevular yüklenemedi.')}</Alert>
      ) : query.isPending ? (
        <Spinner label="Randevular yükleniyor" />
      ) : query.data.items.length === 0 ? (
        <p className={styles.empty}>{filter.filtered ? 'Bu tarih aralığında randevu yok.' : 'Henüz randevu yok.'}</p>
      ) : (
        <>
          <div className={tableStyles.scroll}>
            <table className={tableStyles.table}>
              <thead>
                <tr>
                  <th scope="col">Tarih</th>
                  <th scope="col">Konu</th>
                  <th scope="col">Tür</th>
                  <th scope="col">Durum</th>
                  <th scope="col">
                    <span className="visually-hidden">İşlemler</span>
                  </th>
                </tr>
              </thead>
              <tbody>
                {query.data.items.map((item) => {
                  const badge = appointmentBadge(item)
                  return (
                    <tr key={item.id}>
                      <td className={styles.nowrap}>{formatAppointmentDateTime(item.date, item.startTime)}</td>
                      <td>{meetingTopicLabels[item.topic]}</td>
                      <td>{meetingTypeLabels[item.meetingType]}</td>
                      <td>
                        <Badge tone={badge.tone}>{badge.label}</Badge>
                      </td>
                      <td>
                        {item.status === 'Completed' && !readOnly ? (
                          <Link to={newNotePath(item)} className={styles.textLink}>
                            Görüşme notu yaz
                          </Link>
                        ) : null}
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
          <Pagination page={page} pageSize={PAGE_SIZE} totalCount={query.data.totalCount} itemLabel="randevu" onPageChange={setPage} />
        </>
      )}
    </Card>
  )
}
