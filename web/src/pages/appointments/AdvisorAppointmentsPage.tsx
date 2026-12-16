import { useQuery } from '@tanstack/react-query'
import { CalendarClock, CalendarDays, List } from 'lucide-react'
import { useState, type ReactNode } from 'react'
import { Link, useSearchParams } from 'react-router'
import { appointmentsApi } from '../../api/appointments'
import type { Appointment, AppointmentView } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { PageHeader } from '../../components/PageHeader'
import { Pagination } from '../../components/Pagination'
import { Spinner } from '../../components/Spinner'
import {
  appointmentBadge,
  appointmentSubtitle,
  formatAppointmentDateTime,
  formatTime,
  newNotePath,
  responseNoteLabel,
} from '../../lib/appointments'
import { calendarBoxParts, formatLocalDate } from '../../lib/format'
import { AdvisorWeekCalendar } from './AdvisorWeekCalendar'
import { NoteActionDialog, ProposeDialog } from './AppointmentDialogs'
import { AppointmentDateFilter } from './AppointmentDateFilter'
import { useAppointmentDateFilter } from './useAppointmentDateFilter'
import { AvailabilityDialog } from './AvailabilityDialog'
import styles from './Appointments.module.css'
import { errorText, useAppointmentMutation } from './useAppointmentMutation'

const PAGE_SIZE = 10

type DialogState =
  | { kind: 'reject'; item: Appointment }
  | { kind: 'cancel'; item: Appointment }
  | { kind: 'propose'; item: Appointment }
  | { kind: 'availability' }
  | null

/**
 * Danışmanın randevu yönetimi (rapor F9). Liste görünümleri sunucuda, yalnızca danışmanın aktif öğrencileriyle hesaplanır;
 * düğmeleri sunucunun yetki bayrakları (canApprove, canCancel, canMarkOutcome …) belirler.
 */
export function AdvisorAppointmentsPage() {
  const [dialog, setDialog] = useState<DialogState>(null)
  // Liste | Haftalık takvim (Salı revizyonu, madde 5); seçim adreste kalır (?gorunum=takvim)
  const [searchParams, setSearchParams] = useSearchParams()
  const calendar = searchParams.get('gorunum') === 'takvim'
  const setView = (next: 'liste' | 'takvim') =>
    setSearchParams(
      (current) => {
        const params = new URLSearchParams(current)
        if (next === 'takvim') params.set('gorunum', 'takvim')
        else params.delete('gorunum')
        return params
      },
      { replace: true },
    )
  const [completed, setCompleted] = useState<Appointment | null>(null)
  const approve = useAppointmentMutation((id: number) => appointmentsApi.approve(id))
  const complete = useAppointmentMutation((id: number) => appointmentsApi.complete(id), setCompleted)
  const noShow = useAppointmentMutation((id: number) => appointmentsApi.noShow(id), () => setCompleted(null))
  const actionError = [approve, complete, noShow].find((m) => m.isError)?.error

  const busy = (mutation: { isPending: boolean; variables?: number }, id: number) => mutation.isPending && mutation.variables === id

  return (
    <>
      <PageHeader
        title="Randevular"
        description="Öğrencilerinizin randevu talepleri ve randevularınız."
        actions={
          <div className={styles.headerActions}>
            <div className={styles.viewToggle} role="group" aria-label="Görünüm">
              <button type="button" className={styles.viewOption} aria-pressed={!calendar} onClick={() => setView('liste')}>
                <List size={16} aria-hidden="true" /> Liste
              </button>
              <button type="button" className={styles.viewOption} aria-pressed={calendar} onClick={() => setView('takvim')}>
                <CalendarDays size={16} aria-hidden="true" /> Haftalık takvim
              </button>
            </div>
            <Button variant="secondary" onClick={() => setDialog({ kind: 'availability' })}>
              <CalendarClock size={18} aria-hidden="true" /> Müsait saatlerim
            </Button>
          </div>
        }
      />
      {actionError ? <Alert>{errorText(actionError, 'İşlem yapılamadı. Lütfen tekrar deneyin.')}</Alert> : null}
      {completed ? (
        <Alert variant="info">
          {completed.studentFirstName} {completed.studentLastName} ile görüşme tamamlandı olarak işaretlendi.{' '}
          <Link to={newNotePath(completed)}>Görüşme notu yaz</Link>
        </Alert>
      ) : null}

      {calendar ? (
        <AdvisorWeekCalendar
          actions={{
            approve: (item) => approve.mutate(item.id),
            propose: (item) => setDialog({ kind: 'propose', item }),
            reject: (item) => setDialog({ kind: 'reject', item }),
            cancel: (item) => setDialog({ kind: 'cancel', item }),
            complete: (item) => complete.mutate(item.id),
            noShow: (item) => noShow.mutate(item.id),
          }}
        />
      ) : (
        <div className={styles.advisorGrid}>
          <AppointmentSection
            title="Müsait saatlerinizin dışında kalan randevular"
            view="OutsideAvailability"
            empty="Müsait saatlerinizin dışında kalan randevu yok."
            hideWhenEmpty
            warning="Müsait saatlerinizi değiştirdiğiniz için bu randevular artık müsait saatlerinizin dışında. Öğrenciye yeni saat önerin ya da randevuyu iptal edin; işlem yapmazsanız randevu olduğu gibi kalır."
            showBadge
            actions={(item) => (
              <>
                {item.canPropose ? (
                  <Button className={styles.smallButton} onClick={() => setDialog({ kind: 'propose', item })}>
                    Yeni saat öner
                  </Button>
                ) : null}
                {item.canCancel ? (
                  <Button variant="secondary" className={styles.smallButton} onClick={() => setDialog({ kind: 'cancel', item })}>
                    İptal et
                  </Button>
                ) : item.canReject ? (
                  <Button variant="secondary" className={styles.smallButton} onClick={() => setDialog({ kind: 'reject', item })}>
                    {item.status === 'Proposed' ? 'Öneriyi geri çek' : 'Reddet'}
                  </Button>
                ) : null}
              </>
            )}
          />

          <AppointmentSection
            title="Bekleyen talepler"
            view="Pending"
            empty="Bekleyen randevu talebi yok."
            meta={(item) => `Talep: ${formatLocalDate(item.createdAt)}`}
            actions={(item) => (
              <>
                {item.canApprove ? (
                  <Button className={styles.smallButton} loading={busy(approve, item.id)} onClick={() => approve.mutate(item.id)}>
                    Onayla
                  </Button>
                ) : null}
                {item.canPropose ? (
                  <Button variant="secondary" className={styles.smallButton} onClick={() => setDialog({ kind: 'propose', item })}>
                    Başka saat öner
                  </Button>
                ) : null}
                {item.canReject ? (
                  <Button variant="secondary" className={styles.smallButton} onClick={() => setDialog({ kind: 'reject', item })}>
                    Reddet
                  </Button>
                ) : null}
              </>
            )}
          />

          <AppointmentSection
            title="Öğrencinin yanıtını bekleyen öneriler"
            view="Proposed"
            empty="Yanıt bekleyen saat öneriniz yok."
            hideWhenEmpty
            actions={(item) =>
              item.canReject ? (
                <Button variant="secondary" className={styles.smallButton} onClick={() => setDialog({ kind: 'reject', item })}>
                  Öneriyi geri çek
                </Button>
              ) : null
            }
          />

          <AppointmentSection
            title="Yaklaşan randevular"
            view="Upcoming"
            empty="Yaklaşan randevu yok."
            actions={(item) =>
              item.canCancel ? (
                <Button variant="secondary" className={styles.smallButton} onClick={() => setDialog({ kind: 'cancel', item })}>
                  İptal et
                </Button>
              ) : null
            }
          />

          <AppointmentSection
            title="Sonuç bekleyenler"
            view="Outcome"
            empty="Sonucu işaretlenecek randevu yok."
            note="Saati geçen randevuların görüşmenin yapılıp yapılmadığını işaretleyin."
            actions={(item) =>
              item.canMarkOutcome ? (
                <>
                  <Button className={styles.smallButton} loading={busy(complete, item.id)} onClick={() => complete.mutate(item.id)}>
                    Tamamlandı
                  </Button>
                  <Button variant="secondary" className={styles.smallButton} loading={busy(noShow, item.id)} onClick={() => noShow.mutate(item.id)}>
                    Gelmedi
                  </Button>
                </>
              ) : null
            }
          />

          <AppointmentSection
            title="Geçmiş"
            view="Past"
            empty="Geçmiş randevu yok."
            showBadge
            dateFilter
            actions={(item) => (
              <>
                {item.status === 'Completed' ? (
                  <Link to={newNotePath(item)} className={styles.textLink}>
                    Görüşme notu yaz
                  </Link>
                ) : null}
                {item.canMarkOutcome ? (
                  <Button
                    variant="secondary"
                    className={styles.smallButton}
                    loading={busy(item.status === 'Completed' ? noShow : complete, item.id)}
                    onClick={() => (item.status === 'Completed' ? noShow.mutate(item.id) : complete.mutate(item.id))}
                  >
                    {item.status === 'Completed' ? 'Gelmedi olarak düzelt' : 'Tamamlandı olarak düzelt'}
                  </Button>
                ) : null}
              </>
            )}
          />
        </div>
      )}

      {dialog?.kind === 'reject' ? (
        <NoteActionDialog
          title={dialog.item.status === 'Proposed' ? 'Öneriyi geri çek' : 'Talebi reddet'}
          description={`${dialog.item.studentFirstName} ${dialog.item.studentLastName} · ${formatAppointmentDateTime(dialog.item.date, dialog.item.startTime)}. Talep reddedilecek.`}
          confirmLabel="Reddet"
          noteLabel="Öğrenciye açıklama"
          action={(note) => appointmentsApi.reject(dialog.item.id, note)}
          onClose={() => setDialog(null)}
        />
      ) : null}
      {dialog?.kind === 'cancel' ? (
        <NoteActionDialog
          title="Randevuyu iptal et"
          description={`${dialog.item.studentFirstName} ${dialog.item.studentLastName} · ${formatAppointmentDateTime(dialog.item.date, dialog.item.startTime)} randevusu iptal edilecek.`}
          confirmLabel="İptal et"
          noteLabel="Öğrenciye açıklama"
          noteRequired
          action={(note) => appointmentsApi.cancel(dialog.item.id, note)}
          onClose={() => setDialog(null)}
        />
      ) : null}
      {dialog?.kind === 'propose' ? <ProposeDialog appointment={dialog.item} onClose={() => setDialog(null)} /> : null}
      {dialog?.kind === 'availability' ? <AvailabilityDialog onClose={() => setDialog(null)} /> : null}
    </>
  )
}

function AppointmentSection({
  title,
  view,
  empty,
  note,
  warning,
  meta,
  actions,
  showBadge,
  hideWhenEmpty,
  dateFilter,
}: {
  title: string
  view: AppointmentView
  empty: string
  note?: string
  /** Bölümün başında uyarı kutusu (müsaitlik dışında kalan randevular) */
  warning?: string
  meta?: (item: Appointment) => string
  actions: (item: Appointment) => ReactNode
  showBadge?: boolean
  hideWhenEmpty?: boolean
  /** Tarih filtresi gösterilsin mi (Geçmiş); süzme sunucuda, filtre değişince ilk sayfaya dönülür */
  dateFilter?: boolean
}) {
  const [page, setPage] = useState(1)
  const filter = useAppointmentDateFilter(() => setPage(1))
  const range = dateFilter ? filter.range : {}
  const rangeError = dateFilter ? filter.rangeError : undefined
  const query = useQuery({
    queryKey: ['appointments', view, page, range.from ?? null, range.to ?? null],
    queryFn: () => appointmentsApi.list(view, page, PAGE_SIZE, undefined, range),
    enabled: !rangeError,
  })

  if (hideWhenEmpty && query.data?.totalCount === 0) return null

  return (
    <Card title={title}>
      {warning ? <Alert>{warning}</Alert> : null}
      {note ? <p className={styles.sectionNote}>{note}</p> : null}
      {dateFilter ? <AppointmentDateFilter filter={filter} /> : null}
      {rangeError ? null : query.isError ? (
        <Alert>{errorText(query.error, 'Randevular yüklenemedi.')}</Alert>
      ) : query.isPending ? (
        <Spinner label={`${title} yükleniyor`} />
      ) : query.data.items.length === 0 ? (
        <p className={styles.empty}>{dateFilter && filter.filtered ? 'Bu tarih aralığında randevu yok.' : empty}</p>
      ) : (
        <>
          <ul className={styles.list}>
            {query.data.items.map((item) => (
              <AppointmentRow key={item.id} item={item} meta={meta?.(item)} actions={actions(item)} showBadge={showBadge} />
            ))}
          </ul>
          {query.data.totalCount > PAGE_SIZE ? (
            <Pagination page={page} pageSize={PAGE_SIZE} totalCount={query.data.totalCount} itemLabel="randevu" onPageChange={setPage} />
          ) : null}
        </>
      )}
    </Card>
  )
}

function AppointmentRow({ item, meta, actions, showBadge }: { item: Appointment; meta?: string; actions: ReactNode; showBadge?: boolean }) {
  const { weekday, day } = calendarBoxParts(item.date)
  const badge = appointmentBadge(item)
  return (
    <li className={styles.row}>
      <span className={styles.dateBox} aria-hidden="true">
        <span className={styles.dateWeekday}>{weekday}</span>
        <span className={styles.dateDay}>{day}</span>
      </span>
      <div className={styles.rowMain}>
        <div className={styles.rowTitle}>
          <span className="visually-hidden">{formatAppointmentDateTime(item.date, item.startTime)} · </span>
          <span aria-hidden="true">{formatTime(item.startTime)} · </span>
          <Link to={`/ogrencilerim/${item.studentId}`}>
            {item.studentFirstName} {item.studentLastName}
          </Link>
        </div>
        <div className={styles.rowMeta}>
          {appointmentSubtitle(item)}
          {meta ? ` · ${meta}` : ''}
        </div>
        {item.description ? <div className={styles.rowDescription}>{item.description}</div> : null}
        {item.responseNote ? <div className={styles.rowDescription}>{responseNoteLabel(item, 'advisor')}: {item.responseNote}</div> : null}
      </div>
      {showBadge || item.effectiveStatus === 'Proposed' ? (
        <div className={styles.badges}>
          <Badge tone={badge.tone}>{badge.label}</Badge>
        </div>
      ) : null}
      <div className={styles.rowActions}>{actions}</div>
    </li>
  )
}
