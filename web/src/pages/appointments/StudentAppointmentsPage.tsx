import { useQuery } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { appointmentsApi } from '../../api/appointments'
import type { Appointment, AppointmentSlots, MeetingTopic, MeetingType } from '../../api/types'
import { AdvisorCard } from '../../components/AdvisorCard'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { PageHeader } from '../../components/PageHeader'
import { Pagination } from '../../components/Pagination'
import { Select } from '../../components/Select'
import { Spinner } from '../../components/Spinner'
import tableStyles from '../../components/Table.module.css'
import { TextArea } from '../../components/TextArea'
import { TextField } from '../../components/TextField'
import { WeekSlotPicker, type SelectedSlot } from '../../components/WeekSlotPicker'
import {
  appointmentBadge,
  appointmentMeetingTypes,
  formatAppointmentDateTime,
  formatDayMonth,
  formatSlotLong,
  formatTime,
  responseNoteLabel,
} from '../../lib/appointments'
import { appointmentTopicLabel, meetingTopicLabels, meetingTypeLabels } from '../../lib/format'
import { NoteActionDialog } from './AppointmentDialogs'
import styles from './Appointments.module.css'
import { errorText, useAppointmentMutation } from './useAppointmentMutation'

const PAGE_SIZE = 10
const DESCRIPTION_MAX = 500
/** Sunucudaki AppointmentRules.TopicTitleMaxLength ile aynı. */
const TOPIC_TITLE_MAX = 100
const topicOptions = (Object.keys(meetingTopicLabels) as MeetingTopic[]).map((t) => ({ value: t, label: meetingTopicLabels[t] }))

/**
 * Öğrencinin randevu ekranı (tasarım: "13 · Randevu talebi (öğrenci).png", rapor Senaryo 3).
 * Danışman ve dilimler sunucudan gelir: öğrenci yalnızca aktif danışmanından, onun müsait saatlerinden talep eder.
 */
export function StudentAppointmentsPage() {
  const [week, setWeek] = useState<string>()
  const slots = useQuery({ queryKey: ['appointment-slots', week], queryFn: () => appointmentsApi.slots(week) })

  return (
    <>
      <PageHeader
        title="Randevu talebi oluştur"
        description="Danışmanınızın müsait olduğu saatlerden birini seçin. Talebiniz yanıtlanınca bu sayfada görürsünüz."
      />
      {slots.isError ? (
        <Alert>{errorText(slots.error, 'Randevu saatleri yüklenemedi.')}</Alert>
      ) : slots.isPending ? (
        <Spinner label="Randevu saatleri yükleniyor" />
      ) : slots.data.advisor === null ? (
        <Alert variant="info">Henüz atanmış bir danışmanınız yok. Danışmanınız atandığında buradan randevu talep edebilirsiniz.</Alert>
      ) : (
        <>
          <AdvisorCard advisor={slots.data.advisor} />
          <RequestForm slots={slots.data} busy={slots.isFetching} onWeekChange={setWeek} />
        </>
      )}
      <MyRequests />
    </>
  )
}

function RequestForm({ slots, busy, onWeekChange }: { slots: AppointmentSlots; busy: boolean; onWeekChange: (week: string) => void }) {
  const [selected, setSelected] = useState<SelectedSlot | null>(null)
  const [meetingType, setMeetingType] = useState<MeetingType>('InPerson')
  const [topic, setTopic] = useState<MeetingTopic>('AcademicStatus')
  const [topicTitle, setTopicTitle] = useState('')
  const [topicTitleError, setTopicTitleError] = useState<string>()
  const [description, setDescription] = useState('')
  const [error, setError] = useState<string>()
  const [sent, setSent] = useState(false)
  const mutation = useAppointmentMutation(
    (slot: SelectedSlot) =>
      appointmentsApi.create({
        date: slot.date,
        startTime: slot.startTime,
        meetingType,
        topic,
        // Başlık yalnızca "Diğer" konusunda gönderilir (sunucu başka konularda zaten yok sayar)
        topicTitle: topic === 'Other' ? topicTitle.trim() : null,
        description: description.trim() || null,
      }),
    () => {
      setSelected(null)
      setTopicTitle('')
      setDescription('')
      setSent(true)
    },
  )

  const submit = (event: FormEvent) => {
    event.preventDefault()
    // Kural sunucuda da denetlenir; burada yalnızca hızlı geri bildirim için tekrarlanır
    const missingTitle = topic === 'Other' && topicTitle.trim() === ''
    setTopicTitleError(missingTitle ? 'Konu başlığını yazın.' : undefined)
    if (!selected) {
      setError('Önce bir saat seçin.')
      return
    }
    if (missingTitle) {
      return
    }
    setSent(false)
    mutation.mutate(selected)
  }

  return (
    <div className={styles.requestGrid}>
      <Card title="1. Saat seçin">
        {slots.slots.length === 0 ? (
          <p className={styles.empty}>Danışmanınızın bu hafta müsait saati yok. Sonraki haftalara bakabilirsiniz.</p>
        ) : null}
        <WeekSlotPicker
          data={slots}
          selected={selected}
          onSelect={(slot) => {
            setSelected(slot)
            setError(undefined)
            setSent(false)
          }}
          onWeekChange={(week) => {
            setSelected(null)
            onWeekChange(week)
          }}
          busy={busy}
        />
      </Card>

      <Card title="2. Görüşme detayları">
        <form className={styles.detailsForm} onSubmit={submit} noValidate>
          {!slots.canRequest ? (
            <Alert variant="info">
              Aynı anda en fazla {slots.maxOpenRequests} açık talebiniz olabilir. Yeni talep için mevcut taleplerinizin yanıtlanmasını
              bekleyin veya birini iptal edin.
            </Alert>
          ) : null}
          {mutation.isError ? <Alert>{errorText(mutation.error, 'Talep gönderilemedi. Lütfen tekrar deneyin.')}</Alert> : null}
          {sent ? (
            <Alert variant="info">Talebiniz danışmanınıza iletildi. Durumunu aşağıdaki "Taleplerim" tablosunda görebilirsiniz.</Alert>
          ) : null}

          <fieldset className={styles.typeGroup}>
            <legend className={styles.fieldLabel}>Görüşme türü</legend>
            <div className={styles.typeOptions}>
              {appointmentMeetingTypes.map((type) => (
                <label key={type} className={`${styles.typeOption} ${meetingType === type ? styles.typeOptionActive : ''}`}>
                  <input type="radio" name="meetingType" value={type} checked={meetingType === type} onChange={() => setMeetingType(type)} />
                  {meetingTypeLabels[type]}
                </label>
              ))}
            </div>
          </fieldset>

          <Select
            label="Konu"
            options={topicOptions}
            value={topic}
            onChange={(e) => {
              setTopic(e.target.value as MeetingTopic)
              setTopicTitleError(undefined)
            }}
          />
          {topic === 'Other' ? (
            <TextField
              label="Konu başlığı"
              hint="Görüşmek istediğiniz konuyu kısaca yazın."
              required
              maxLength={TOPIC_TITLE_MAX}
              value={topicTitle}
              error={topicTitleError}
              onChange={(e) => {
                setTopicTitle(e.target.value)
                if (e.target.value.trim()) setTopicTitleError(undefined)
              }}
            />
          ) : null}
          <TextArea
            label="Açıklama (isteğe bağlı)"
            rows={4}
            maxLength={DESCRIPTION_MAX}
            value={description}
            onChange={(e) => setDescription(e.target.value)}
          />

          <div className={styles.selectedBox} aria-live="polite">
            <span className={styles.selectedLabel}>Seçilen saat</span>
            <span className={styles.selectedValue}>
              {selected ? formatSlotLong(selected.date, selected.startTime, selected.endTime) : 'Henüz saat seçilmedi'}
            </span>
          </div>
          {error ? (
            <p className={styles.fieldError} role="alert">
              {error}
            </p>
          ) : null}

          <Button type="submit" fullWidth loading={mutation.isPending} disabled={!slots.canRequest}>
            Talebi gönder
          </Button>
        </form>
      </Card>
    </div>
  )
}

/** "Taleplerim": tüm talepler ve randevular, en yeni tarih önce. Düğmeleri sunucunun yetki bayrakları belirler. */
function MyRequests() {
  const [page, setPage] = useState(1)
  const [cancelling, setCancelling] = useState<Appointment | null>(null)
  const query = useQuery({ queryKey: ['appointments', 'All', page], queryFn: () => appointmentsApi.list('All', page, PAGE_SIZE) })
  const accept = useAppointmentMutation((id: number) => appointmentsApi.accept(id))

  return (
    <Card title="Taleplerim" className={styles.requestsCard}>
      {accept.isError ? <Alert>{errorText(accept.error, 'Önerilen saat kabul edilemedi.')}</Alert> : null}
      {query.isError ? (
        <Alert>{errorText(query.error, 'Talepler yüklenemedi.')}</Alert>
      ) : query.isPending ? (
        <Spinner label="Talepler yükleniyor" />
      ) : query.data.items.length === 0 ? (
        <p className={styles.empty}>Henüz randevu talebiniz yok.</p>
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
                      <td>{appointmentTopicLabel(item)}</td>
                      <td>{meetingTypeLabels[item.meetingType]}</td>
                      <td className={styles.statusCell}>
                        <Badge tone={badge.tone}>{badge.label}</Badge>
                        {item.timeChanged && item.status === 'Proposed' ? (
                          <div className={styles.cellNote}>
                            İstediğiniz: {formatDayMonth(item.requestedDate)} {formatTime(item.requestedStartTime)} · Önerilen:{' '}
                            {formatTime(item.startTime)}
                          </div>
                        ) : null}
                        {item.responseNote ? <div className={styles.cellNote}>{responseNoteLabel(item, 'student')}: {item.responseNote}</div> : null}
                      </td>
                      <td>
                        <div className={styles.rowActions}>
                          {item.canAccept ? (
                            <Button
                              variant="primary"
                              className={styles.smallButton}
                              loading={accept.isPending && accept.variables === item.id}
                              onClick={() => accept.mutate(item.id)}
                            >
                              Kabul et
                            </Button>
                          ) : null}
                          {item.canCancel ? (
                            <Button variant="secondary" className={styles.smallButton} onClick={() => setCancelling(item)}>
                              İptal et
                            </Button>
                          ) : null}
                        </div>
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
          <Pagination page={page} pageSize={PAGE_SIZE} totalCount={query.data.totalCount} itemLabel="talep" onPageChange={setPage} />
        </>
      )}

      {cancelling ? (
        <NoteActionDialog
          title="Talebi iptal et"
          description={`${formatAppointmentDateTime(cancelling.date, cancelling.startTime)} tarihli ${
            cancelling.status === 'Approved' ? 'randevunuz' : 'talebiniz'
          } iptal edilecek.`}
          confirmLabel="İptal et"
          noteLabel="Danışmanınıza açıklama"
          action={(note) => appointmentsApi.cancel(cancelling.id, note)}
          onClose={() => setCancelling(null)}
        />
      ) : null}
    </Card>
  )
}
