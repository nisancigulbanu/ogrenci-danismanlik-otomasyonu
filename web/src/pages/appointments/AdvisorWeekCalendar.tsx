import { useQuery } from '@tanstack/react-query'
import { ChevronLeft, ChevronRight } from 'lucide-react'
import { useState, type CSSProperties } from 'react'
import { appointmentsApi, availabilityApi } from '../../api/appointments'
import type { Appointment, AvailabilityWindow, DayOfWeek } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { Dialog } from '../../components/Dialog'
import { Spinner } from '../../components/Spinner'
import {
  addDaysIso,
  appointmentBadge,
  appointmentSubtitle,
  formatDayLong,
  formatTime,
  minutesOfDay,
  mondayOf,
  weekRangeLabel,
} from '../../lib/appointments'
import { calendarBoxParts, todayIsoDate } from '../../lib/format'
import { errorText } from './useAppointmentMutation'
import styles from './AdvisorWeekCalendar.module.css'

/** Takvim kutusuna tıklanınca açılan pencerede yapılabilecek işlemler (sayfadaki mevcut akışlar kullanılır). */
export interface CalendarActions {
  approve: (item: Appointment) => void
  propose: (item: Appointment) => void
  reject: (item: Appointment) => void
  cancel: (item: Appointment) => void
  complete: (item: Appointment) => void
  noShow: (item: Appointment) => void
}

const WEEK_DAYS: DayOfWeek[] = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday']
/** Bir dakikanın yüksekliği (px): 20 dakikalık randevu 52 px (saat, ad ve durum okunur). */
const PX_PER_MINUTE = 2.6
const DEFAULT_START = 9 * 60
const DEFAULT_END = 17 * 60
/** Takvimde gösterilen durumlar: reddedilen ve iptal edilenler yer kaplamaz. */
const SHOWN = new Set(['Pending', 'Proposed', 'Approved', 'AwaitingOutcome', 'Completed', 'NoShow'])

type Kind = 'approved' | 'pending' | 'proposed' | 'done'

/** Renk tek başına anlam taşımaz: her kutuda durum metni de yazar (arayüz kuralı). */
function kindOf(item: Appointment): Kind {
  switch (item.effectiveStatus) {
    case 'Pending':
      return 'pending'
    case 'Proposed':
      return 'proposed'
    case 'Approved':
    case 'AwaitingOutcome':
      return 'approved'
    default:
      return 'done'
  }
}

async function loadWeek(from: string, to: string): Promise<Appointment[]> {
  // Bir haftada 50'den fazla randevu beklenmez; yine de sayfalar sonuna kadar okunur
  const items: Appointment[] = []
  for (let page = 1; ; page++) {
    const result = await appointmentsApi.list('All', page, 50, undefined, { from, to })
    items.push(...result.items)
    if (page * result.pageSize >= result.totalCount) return items
  }
}

/**
 * Danışmanın haftalık randevu takvimi (Salı revizyonu, madde 5). Pazartesi–cuma sütunlarında müsait saatler açık yeşil
 * zemin, randevular renkli kutular: onaylı (lacivert), onay bekleyen (turuncu), öğrencinin yanıtını bekleyen öneri
 * (turuncu kesikli), geçmiş (gri). Kutuya tıklanınca onay / saat değiştirme / iptal penceresi açılır; işlemler liste
 * görünümüyle aynı akışları ve sunucunun yetki bayraklarını (canApprove, canPropose …) kullanır.
 */
export function AdvisorWeekCalendar({ actions }: { actions: CalendarActions }) {
  const today = todayIsoDate()
  const [weekStart, setWeekStart] = useState(() => mondayOf(today))
  const [selected, setSelected] = useState<Appointment | null>(null)
  const weekEnd = addDaysIso(weekStart, 4)

  const appointments = useQuery({
    queryKey: ['appointments', 'week', weekStart],
    queryFn: () => loadWeek(weekStart, weekEnd),
  })
  const availability = useQuery({ queryKey: ['availability', 'current'], queryFn: () => availabilityApi.mine() })

  const items = (appointments.data ?? []).filter((a) => SHOWN.has(a.effectiveStatus))
  const windows = availability.data?.windows ?? []

  // Görünen saat aralığı: müsaitlik ve randevuları kapsayan tam saatler (varsayılan 09:00–17:00)
  const starts = [...windows.map((w) => minutesOfDay(w.startTime)), ...items.map((a) => minutesOfDay(a.startTime))]
  const ends = [...windows.map((w) => minutesOfDay(w.endTime)), ...items.map((a) => minutesOfDay(a.endTime))]
  const dayStart = Math.floor(Math.min(DEFAULT_START, ...starts) / 60) * 60
  const dayEnd = Math.ceil(Math.max(DEFAULT_END, ...ends) / 60) * 60
  const hours = Array.from({ length: (dayEnd - dayStart) / 60 }, (_, i) => dayStart / 60 + i)
  const position = (start: string, end: string): CSSProperties => ({
    top: (minutesOfDay(start) - dayStart) * PX_PER_MINUTE,
    height: Math.max((minutesOfDay(end) - minutesOfDay(start)) * PX_PER_MINUTE, 22),
  })

  const run = (action: (item: Appointment) => void) => {
    if (!selected) return
    action(selected)
    setSelected(null)
  }

  return (
    <Card
      title="Haftalık takvim"
      actions={
        <div className={styles.nav}>
          <Button variant="secondary" onClick={() => setWeekStart(addDaysIso(weekStart, -7))} aria-label="Önceki hafta">
            <ChevronLeft size={16} aria-hidden="true" />
          </Button>
          <span className={styles.range} aria-live="polite">
            {weekRangeLabel(weekStart)}
          </span>
          <Button variant="secondary" onClick={() => setWeekStart(addDaysIso(weekStart, 7))} aria-label="Sonraki hafta">
            <ChevronRight size={16} aria-hidden="true" />
          </Button>
          <Button variant="secondary" onClick={() => setWeekStart(mondayOf(today))} disabled={weekStart === mondayOf(today)}>
            Bu hafta
          </Button>
        </div>
      }
    >
      <ul className={styles.legend} aria-label="Renklerin anlamı">
        <li>
          <span className={`${styles.swatch} ${styles.available}`} aria-hidden="true" /> Müsait saat
        </li>
        <li>
          <span className={`${styles.swatch} ${styles.approved}`} aria-hidden="true" /> Onaylı
        </li>
        <li>
          <span className={`${styles.swatch} ${styles.pending}`} aria-hidden="true" /> Onay bekliyor
        </li>
        <li>
          <span className={`${styles.swatch} ${styles.proposed}`} aria-hidden="true" /> Öğrencinin yanıtı bekleniyor
        </li>
        <li>
          <span className={`${styles.swatch} ${styles.done}`} aria-hidden="true" /> Geçmiş
        </li>
      </ul>

      {appointments.isError || availability.isError ? (
        <Alert>{errorText(appointments.error ?? availability.error, 'Takvim yüklenemedi.')}</Alert>
      ) : appointments.isPending || availability.isPending ? (
        <Spinner label="Takvim yükleniyor" />
      ) : (
        <div className={styles.scroll}>
          <div className={styles.grid} style={{ '--day-height': `${(dayEnd - dayStart) * PX_PER_MINUTE}px` } as CSSProperties}>
            <div className={styles.corner} />
            {WEEK_DAYS.map((day, i) => {
              const date = addDaysIso(weekStart, i)
              const parts = calendarBoxParts(date)
              return (
                <div key={day} className={`${styles.dayHeader} ${date === today ? styles.today : ''}`}>
                  <span className={styles.weekday}>{parts.weekday}</span>
                  <span className={styles.dayNumber}>{parts.day}</span>
                </div>
              )
            })}

            <div className={styles.hours} aria-hidden="true">
              {hours.map((h) => (
                <span key={h} className={styles.hour} style={{ top: (h * 60 - dayStart) * PX_PER_MINUTE }}>
                  {String(h).padStart(2, '0')}:00
                </span>
              ))}
            </div>

            {WEEK_DAYS.map((day, i) => {
              const date = addDaysIso(weekStart, i)
              const dayWindows = windows.filter((w: AvailabilityWindow) => w.dayOfWeek === day)
              const dayItems = items.filter((a) => a.date === date)
              return (
                <div key={day} className={styles.dayColumn} role="group" aria-label={formatDayLong(date)}>
                  {hours.map((h) => (
                    <span key={h} className={styles.hourLine} style={{ top: (h * 60 - dayStart) * PX_PER_MINUTE }} aria-hidden="true" />
                  ))}
                  {dayWindows.map((w) => (
                    <div
                      key={w.startTime}
                      className={styles.window}
                      style={position(w.startTime, w.endTime)}
                      title={`Müsait: ${formatTime(w.startTime)}–${formatTime(w.endTime)}`}
                    />
                  ))}
                  {dayItems.map((item) => {
                    const badge = appointmentBadge(item)
                    return (
                      <button
                        key={item.id}
                        type="button"
                        className={`${styles.event} ${styles[kindOf(item)]}`}
                        style={position(item.startTime, item.endTime)}
                        onClick={() => setSelected(item)}
                        aria-label={`${formatTime(item.startTime)} ${item.studentFirstName} ${item.studentLastName}, ${badge.label}`}
                      >
                        <span className={styles.eventTime}>{formatTime(item.startTime)}</span>
                        <span className={styles.eventName}>
                          {item.studentFirstName} {item.studentLastName}
                        </span>
                        <span className={styles.eventStatus}>{badge.label}</span>
                      </button>
                    )
                  })}
                </div>
              )
            })}
          </div>
          {items.length === 0 ? <p className={styles.empty}>Bu hafta randevu yok.</p> : null}
        </div>
      )}

      {selected ? (
        <Dialog title={`${selected.studentFirstName} ${selected.studentLastName}`} size="small" onClose={() => setSelected(null)}>
          <div className={styles.detail}>
            <p className={styles.detailTime}>
              {formatDayLong(selected.date)}, {formatTime(selected.startTime)}–{formatTime(selected.endTime)}
            </p>
            <p className={styles.detailMeta}>
              {appointmentSubtitle(selected)} · {appointmentBadge(selected).label}
            </p>
            {selected.description ? <p className={styles.detailText}>{selected.description}</p> : null}
            <div className={styles.detailActions}>
              {selected.canApprove ? <Button onClick={() => run(actions.approve)}>Onayla</Button> : null}
              {selected.canPropose ? (
                <Button variant="secondary" onClick={() => run(actions.propose)}>
                  {selected.status === 'Approved' ? 'Saati değiştir' : 'Başka saat öner'}
                </Button>
              ) : null}
              {selected.canReject ? (
                <Button variant="secondary" onClick={() => run(actions.reject)}>
                  {selected.status === 'Proposed' ? 'Öneriyi geri çek' : 'Reddet'}
                </Button>
              ) : null}
              {selected.canCancel ? (
                <Button variant="secondary" onClick={() => run(actions.cancel)}>
                  İptal et
                </Button>
              ) : null}
              {selected.canMarkOutcome && selected.effectiveStatus === 'AwaitingOutcome' ? (
                <>
                  <Button onClick={() => run(actions.complete)}>Tamamlandı</Button>
                  <Button variant="secondary" onClick={() => run(actions.noShow)}>
                    Gelmedi
                  </Button>
                </>
              ) : null}
            </div>
          </div>
        </Dialog>
      ) : null}
    </Card>
  )
}
