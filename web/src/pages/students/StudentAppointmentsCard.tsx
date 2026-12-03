import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router'
import { appointmentsApi } from '../../api/appointments'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Card } from '../../components/Card'
import { Pagination } from '../../components/Pagination'
import { Select } from '../../components/Select'
import { Spinner } from '../../components/Spinner'
import tableStyles from '../../components/Table.module.css'
import { TextField } from '../../components/TextField'
import {
  appointmentBadge,
  appointmentDatePresetLabels,
  appointmentDateRange,
  formatAppointmentDateTime,
  newNotePath,
  type AppointmentDatePreset,
} from '../../lib/appointments'
import { meetingTopicLabels, meetingTypeLabels, todayIsoDate } from '../../lib/format'
import styles from '../appointments/Appointments.module.css'
import cardStyles from './StudentAppointmentsCard.module.css'
import { errorText } from '../appointments/useAppointmentMutation'

const PAGE_SIZE = 5

const presetOptions = Object.entries(appointmentDatePresetLabels).map(([value, label]) => ({ value, label }))

/**
 * Öğrenci detayındaki randevular (danışman). Yalnızca bu danışmanla olan randevular gelir (yetki sunucuda); en yeni önce.
 * Onay, öneri ve sonuç işaretleme Randevular ekranındadır; tamamlanan randevudan görüşme notu buradan da yazılabilir.
 * readOnly (bölüm başkanı): öğrencinin tüm randevuları, işlem bağlantısı olmadan.
 * Tarih filtresi (Tümü / Son 7 gün / Son 30 gün / Tarih aralığı) sunucuda uygulanır; sayfalama ve toplam sayı doğru kalır.
 */
export function StudentAppointmentsCard({ studentId, readOnly = false }: { studentId: number; readOnly?: boolean }) {
  const [page, setPage] = useState(1)
  const [preset, setPreset] = useState<AppointmentDatePreset>('all')
  const [custom, setCustom] = useState({ from: '', to: '' })
  const range = appointmentDateRange(preset, custom, todayIsoDate())
  // Ters aralıkta istek atılmaz; hata alanın altında gösterilir (sunucu da 400 döner)
  const rangeError = range.from && range.to && range.from > range.to ? 'Bitiş tarihi başlangıç tarihinden önce olamaz.' : undefined
  // Anahtar 'appointments' ile başlar: randevu işlemleri (useAppointmentMutation) bu listeyi de yeniler
  const query = useQuery({
    queryKey: ['appointments', 'All', page, studentId, range.from ?? null, range.to ?? null],
    queryFn: () => appointmentsApi.list('All', page, PAGE_SIZE, studentId, range),
    enabled: !rangeError,
  })

  // Filtre değişince ilk sayfaya dönülür
  const changePreset = (value: AppointmentDatePreset) => {
    setPreset(value)
    setPage(1)
  }
  const changeCustom = (key: 'from' | 'to', value: string) => {
    setCustom((current) => ({ ...current, [key]: value }))
    setPage(1)
  }
  const filtered = preset !== 'all'

  return (
    <Card
      title="Randevular"
      actions={readOnly ? undefined : <Link to="/randevular" className={styles.textLink}>Randevular ekranı</Link>}
    >
      <div className={cardStyles.filters}>
        <Select
          label="Tarih"
          options={presetOptions}
          value={preset}
          onChange={(e) => changePreset(e.target.value as AppointmentDatePreset)}
        />
        {preset === 'custom' ? (
          <>
            <TextField
              label="Başlangıç"
              type="date"
              value={custom.from}
              max={custom.to || undefined}
              onChange={(e) => changeCustom('from', e.target.value)}
            />
            <TextField
              label="Bitiş"
              type="date"
              value={custom.to}
              min={custom.from || undefined}
              onChange={(e) => changeCustom('to', e.target.value)}
              error={rangeError}
            />
          </>
        ) : null}
      </div>

      {rangeError ? null : query.isError ? (
        <Alert>{errorText(query.error, 'Randevular yüklenemedi.')}</Alert>
      ) : query.isPending ? (
        <Spinner label="Randevular yükleniyor" />
      ) : query.data.items.length === 0 ? (
        <p className={styles.empty}>{filtered ? 'Bu tarih aralığında randevu yok.' : 'Henüz randevu yok.'}</p>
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
