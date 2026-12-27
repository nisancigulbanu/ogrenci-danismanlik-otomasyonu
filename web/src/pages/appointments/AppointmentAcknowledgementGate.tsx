import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ArrowRight, CalendarCheck, CalendarClock } from 'lucide-react'
import { appointmentsApi } from '../../api/appointments'
import { ApiError } from '../../api/client'
import type { AppointmentAcknowledgementItem } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Button } from '../../components/Button'
import { Dialog } from '../../components/Dialog'
import { formatDayLong, formatTime } from '../../lib/appointments'
import { meetingTopicLabels, meetingTypeLabels } from '../../lib/format'
import { errorText } from './useAppointmentMutation'
import styles from './AppointmentAcknowledgementGate.module.css'

const acknowledgementsKey = ['appointments', 'acknowledgements'] as const

/**
 * Zorunlu randevu bilgilendirmesi (Salı revizyonu, madde 3). Danışman randevuyu onayladığında ya da saatini
 * değiştirdiğinde öğrencinin ekranında kapatılamayan bir kutu çıkar: dışarı tıklamak ve Esc kapatmaz, eski/yeni saat
 * açıkça görünür. "Okudum, anladım" denmeden uygulamada işlem yapılamaz. Birden fazla bildirim varsa sırayla gelir.
 * Okundu bilgisi sunucuda tutulur (başka cihazda okunduysa burada da çıkmaz).
 */
export function AppointmentAcknowledgementGate() {
  const queryClient = useQueryClient()
  const query = useQuery({
    queryKey: acknowledgementsKey,
    queryFn: appointmentsApi.acknowledgements,
    // Danışman yanıtlayınca öğrenci uygulamayı kullanırken de görsün
    refetchInterval: 60_000,
  })
  const acknowledge = useMutation({
    // Kutuda gösterilen saat gönderilir; sunucu saatin bu arada değişmediğini denetler
    mutationFn: (item: AppointmentAcknowledgementItem) =>
      appointmentsApi.acknowledge(item.id, { date: item.date, startTime: item.startTime }),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: acknowledgementsKey }),
        queryClient.invalidateQueries({ queryKey: ['notifications'] }),
      ])
    },
    onError: async (error) => {
      // 409: danışman saati yeniden değiştirdi; kutu yeni saatle yenilenir, sunucunun açıklaması üstte kalır
      if (error instanceof ApiError && error.status === 409) {
        await queryClient.invalidateQueries({ queryKey: acknowledgementsKey })
      }
    },
  })

  const items = query.data ?? []
  const current = items[0]
  if (!current) {
    return null
  }

  const rescheduled = current.kind === 'Rescheduled'
  return (
    <Dialog
      // Her bildirim kendi penceresi: odak yeniden ilk düğmeye gelsin
      key={current.id}
      title={rescheduled ? 'Randevu saatiniz değişti' : 'Randevunuz onaylandı'}
      onClose={() => undefined}
      size="small"
      dismissible={false}
    >
      <div className={styles.body}>
        {items.length > 1 ? <p className={styles.counter}>{items.length} bildirimden 1.</p> : null}
        <p className={styles.lead}>
          {rescheduled
            ? `${current.advisorName} randevunuzun saatini değiştirdi.`
            : `${current.advisorName} randevu talebinizi onayladı.`}
        </p>

        {rescheduled ? <TimeChange item={current} /> : <TimeBox item={current} tone="success" label="Randevu saati" />}

        <dl className={styles.details}>
          <div>
            <dt>Görüşme şekli</dt>
            <dd>{meetingTypeLabels[current.meetingType]}</dd>
          </div>
          <div>
            <dt>Konu</dt>
            <dd>{current.topicTitle ?? meetingTopicLabels[current.topic]}</dd>
          </div>
        </dl>

        {current.responseNote ? (
          <div className={styles.note}>
            <span className={styles.noteLabel}>Danışmanınızın açıklaması</span>
            <p>{current.responseNote}</p>
          </div>
        ) : null}

        {current.status === 'Proposed' ? (
          <Alert variant="info">
            Yeni saati Randevularım sayfasından kabul edebilir ya da talebinizi iptal edebilirsiniz.
          </Alert>
        ) : null}

        {acknowledge.isError ? <Alert>{errorText(acknowledge.error, 'Onayınız kaydedilemedi. Tekrar deneyin.')}</Alert> : null}

        <Button fullWidth loading={acknowledge.isPending} onClick={() => acknowledge.mutate(current)}>
          Okudum, anladım
        </Button>
      </div>
    </Dialog>
  )
}

function TimeBox({ item, tone, label }: { item: Pick<AppointmentAcknowledgementItem, 'date' | 'startTime' | 'endTime'>; tone: 'success' | 'old'; label: string }) {
  const Icon = tone === 'success' ? CalendarCheck : CalendarClock
  return (
    <div className={`${styles.timeBox} ${tone === 'old' ? styles.old : styles.new}`}>
      <span className={styles.timeLabel}>{label}</span>
      <span className={styles.time}>
        <Icon size={18} aria-hidden="true" />
        {tone === 'old' ? <s>{formatDayLong(item.date)}, {formatTime(item.startTime)}</s> : (
          <>
            {formatDayLong(item.date)}, {formatTime(item.startTime)}–{formatTime(item.endTime)}
          </>
        )}
      </span>
    </div>
  )
}

function TimeChange({ item }: { item: AppointmentAcknowledgementItem }) {
  return (
    <div className={styles.change}>
      {item.previousDate && item.previousStartTime ? (
        <TimeBox item={{ date: item.previousDate, startTime: item.previousStartTime, endTime: item.previousStartTime }} tone="old" label="Eski saat" />
      ) : null}
      <ArrowRight className={styles.arrow} size={20} aria-hidden="true" />
      <TimeBox item={item} tone="success" label="Yeni saat" />
    </div>
  )
}
