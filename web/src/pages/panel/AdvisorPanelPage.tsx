import { useQuery } from '@tanstack/react-query'
import { Lock } from 'lucide-react'
import { useState, type ReactNode } from 'react'
import { Link } from 'react-router'
import { appointmentsApi } from '../../api/appointments'
import { ApiError } from '../../api/client'
import { dashboardApi } from '../../api/dashboard'
import type { AdvisorDashboard, DashboardAppointment, DashboardStudent, PlannedMeeting } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Avatar } from '../../components/Avatar'
import { Badge } from '../../components/Badge'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { PageHeader } from '../../components/PageHeader'
import { Spinner } from '../../components/Spinner'
import { appointmentSubtitle, formatDayLong, formatTime } from '../../lib/appointments'
import { attentionReasons, classYearRange, dashboardSummary, oldestPendingNote, studentBadge } from '../../lib/dashboard'
import { calendarBoxParts, formatDate, formatLongDateWithWeekday, meetingTopicLabels } from '../../lib/format'
import { ProposeDialog } from '../appointments/AppointmentDialogs'
import { errorText, useAppointmentMutation } from '../appointments/useAppointmentMutation'
import styles from './AdvisorPanelPage.module.css'

/**
 * Danışman paneli (tasarım: "4 · Danışman paneli.png", rapor Senaryo 1).
 * Sağ sütunda randevular (bekleyen talepler, yaklaşan randevular); görüşme notlarındaki takip tarihleri sol sütunda
 * "Planlanan görüşmeler" olarak kalır. Mesajlaşma askıda olduğu için tasarımdaki mesaj KPI'sının yerinde takip KPI'sı var.
 * Tüm sayılar ve listeler sunucuda, danışmanın aktif öğrencileriyle sınırlı hesaplanır.
 */
export function AdvisorPanelPage() {
  const query = useQuery({ queryKey: ['advisor-dashboard'], queryFn: dashboardApi.advisor })

  if (query.isError) {
    return (
      <>
        <PageHeader title="Panel" />
        <Alert>{query.error instanceof ApiError ? query.error.message : 'Panel yüklenemedi.'}</Alert>
      </>
    )
  }
  if (query.isPending) {
    return <Spinner label="Panel yükleniyor" />
  }
  return <Dashboard data={query.data} />
}

function Dashboard({ data }: { data: AdvisorDashboard }) {
  return (
    <>
      <PageHeader
        title={`Hoş geldiniz, ${data.advisorFirstName} Hoca`}
        description={`${formatLongDateWithWeekday(data.today)} · ${dashboardSummary(data)}`}
      />

      <div className={styles.kpis}>
        <Kpi label="Danışmanlıktaki öğrenci" value={data.studentCount} note={classYearRange(data.minClassYear, data.maxClassYear)} obs />
        <Kpi label="Dikkat gerektiren öğrenci" value={data.attentionCount} note={attentionReasons(data)} warning={data.attentionCount > 0} />
        <Kpi
          label="Bekleyen randevu talebi"
          value={data.pendingRequestCount}
          note={oldestPendingNote(data.oldestPendingCreatedAt, data.today)}
        />
        <Kpi
          label="Takip bekleyen öğrenci"
          value={data.followUpCount}
          note={data.overdueFollowUpCount > 0 ? `${data.overdueFollowUpCount} görüşme gecikti` : 'Gecikmiş görüşme yok'}
        />
      </div>

      <div className={styles.columns}>
        <div className={styles.column}>
          <AttentionCard students={data.attentionStudents} total={data.attentionCount} />
          <PlannedMeetingsCard meetings={data.plannedMeetings} total={data.plannedCount} />
        </div>
        <div className={styles.column}>
          <PendingRequestsCard requests={data.pendingRequests} total={data.pendingRequestCount} />
          <UpcomingAppointmentsCard appointments={data.upcomingAppointments} total={data.upcomingCount} />
        </div>
      </div>
    </>
  )
}

function Kpi({ label, value, note, obs, warning }: { label: string; value: number; note: string; obs?: boolean; warning?: boolean }) {
  return (
    <div className={`${styles.kpi} ${obs ? styles.kpiObs : ''}`}>
      <div className={styles.kpiHeader}>
        <span className={styles.kpiLabel}>{label}</span>
        {obs ? (
          <span className={styles.obsChip}>
            <Lock size={12} aria-hidden="true" />
            OBS<span className="visually-hidden"> (salt okunur)</span>
          </span>
        ) : null}
      </div>
      <div className={`${styles.kpiValue} ${warning ? styles.kpiWarning : ''}`}>{value}</div>
      {note ? <div className={styles.kpiNote}>{note}</div> : null}
    </div>
  )
}

function AttentionCard({ students, total }: { students: DashboardStudent[]; total: number }) {
  return (
    <Card
      title="Dikkat gerektiren öğrenciler"
      actions={
        total > 0 ? (
          <Link to="/ogrencilerim?durum=dikkat" className={styles.link}>
            Tümünü gör{total > students.length ? ` (${total})` : ''}
          </Link>
        ) : null
      }
    >
      {students.length === 0 ? (
        <p className={styles.empty}>Dikkat gerektiren öğrenci yok.</p>
      ) : (
        <ul className={styles.list}>
          {students.map((s) => (
            <AttentionRow key={s.id} student={s} />
          ))}
        </ul>
      )}
    </Card>
  )
}

function AttentionRow({ student }: { student: DashboardStudent }) {
  const name = `${student.firstName} ${student.lastName}`
  const badge = studentBadge(student)
  return (
    <li className={styles.row}>
      <Avatar name={name} />
      <div className={styles.rowMain}>
        <Link to={`/ogrencilerim/${student.id}`} className={styles.rowTitle}>
          {name}
        </Link>
        <div className={styles.rowMeta}>
          {student.studentNumber} · {student.classYear}. sınıf ·{' '}
          {student.lastMeetingDate ? `Son görüşme ${formatDate(student.lastMeetingDate)}` : 'Görüşme yok'}
        </div>
      </div>
      <div className={styles.badges} title={badge.fullText}>
        <Badge tone={badge.tone}>{badge.label}</Badge>
        {badge.extraCount > 0 ? (
          <Badge tone="neutral">
            +{badge.extraCount}
            <span className="visually-hidden"> ({badge.fullText})</span>
          </Badge>
        ) : null}
      </div>
    </li>
  )
}

function PlannedMeetingsCard({ meetings, total }: { meetings: PlannedMeeting[]; total: number }) {
  return (
    <Card title="Planlanan görüşmeler">
      {meetings.length === 0 ? (
        <p className={styles.empty}>Planlanmış görüşme yok.</p>
      ) : (
        <ul className={styles.list}>
          {meetings.map((m) => (
            <PlannedRow key={m.studentId} meeting={m} />
          ))}
        </ul>
      )}
      {total > meetings.length ? <p className={styles.more}>{total - meetings.length} görüşme daha</p> : null}
      <p className={styles.note}>Görüşme notlarındaki takip tarihlerinden.</p>
    </Card>
  )
}

/** Tasarım 4: "Bekleyen talepler" kartı; onay ve başka saat önerisi doğrudan buradan yapılabilir. */
function PendingRequestsCard({ requests, total }: { requests: DashboardAppointment[]; total: number }) {
  const [proposing, setProposing] = useState<DashboardAppointment | null>(null)
  const approve = useAppointmentMutation((id: number) => appointmentsApi.approve(id))
  return (
    <Card title="Bekleyen talepler">
      {approve.isError ? <Alert>{errorText(approve.error, 'Talep onaylanamadı.')}</Alert> : null}
      {requests.length === 0 ? (
        <p className={styles.empty}>Bekleyen randevu talebi yok.</p>
      ) : (
        <ul className={styles.requestList}>
          {requests.map((r) => (
            <li key={r.id} className={styles.request}>
              <Link to={`/ogrencilerim/${r.studentId}`} className={styles.rowTitle}>
                {r.firstName} {r.lastName}
              </Link>
              <div className={styles.rowMeta}>
                {formatDayLong(r.date)}, {formatTime(r.startTime)} · {appointmentSubtitle(r)}
              </div>
              <div className={styles.requestActions}>
                <Button loading={approve.isPending && approve.variables === r.id} onClick={() => approve.mutate(r.id)}>
                  Onayla
                </Button>
                <Button variant="secondary" onClick={() => setProposing(r)}>
                  Başka saat öner
                </Button>
              </div>
            </li>
          ))}
        </ul>
      )}
      {total > requests.length ? (
        <Link to="/randevular" className={styles.moreLink}>
          {total - requests.length} talep daha
        </Link>
      ) : null}
      {proposing ? (
        <ProposeDialog
          appointment={{
            id: proposing.id,
            studentFirstName: proposing.firstName,
            studentLastName: proposing.lastName,
            date: proposing.date,
            startTime: proposing.startTime,
          }}
          onClose={() => setProposing(null)}
        />
      ) : null}
    </Card>
  )
}

/** Tasarım 4: "Yaklaşan randevular" (onaylı, başlamamış; en yakını önce). */
function UpcomingAppointmentsCard({ appointments, total }: { appointments: DashboardAppointment[]; total: number }) {
  return (
    <Card title="Yaklaşan randevular">
      {appointments.length === 0 ? (
        <p className={styles.empty}>Yaklaşan randevu yok.</p>
      ) : (
        <ul className={styles.list}>
          {appointments.map((a) => {
            const { weekday, day } = calendarBoxParts(a.date)
            return (
              <li key={a.id} className={styles.row}>
                <DateBox weekday={weekday} day={day} overdue={false} />
                <div className={styles.rowMain}>
                  <div className={styles.rowTitleText}>
                    <span className="visually-hidden">{formatDayLong(a.date)}, </span>
                    {formatTime(a.startTime)} ·{' '}
                    <Link to={`/ogrencilerim/${a.studentId}`} className={styles.rowTitle}>
                      {a.firstName} {a.lastName}
                    </Link>
                  </div>
                  <div className={styles.rowMeta}>{appointmentSubtitle(a)}</div>
                </div>
              </li>
            )
          })}
        </ul>
      )}
      {total > appointments.length ? (
        <Link to="/randevular" className={styles.moreLink}>
          {total - appointments.length} randevu daha
        </Link>
      ) : null}
    </Card>
  )
}


function PlannedRow({ meeting }: { meeting: PlannedMeeting }) {
  const { weekday, day } = calendarBoxParts(meeting.nextMeetingDate)
  return (
    <li className={styles.row}>
      <DateBox weekday={weekday} day={day} overdue={meeting.isOverdue} />
      <div className={styles.rowMain}>
        <Link to={`/ogrencilerim/${meeting.studentId}`} className={styles.rowTitle}>
          {meeting.firstName} {meeting.lastName}
        </Link>
        <div className={styles.rowMeta}>
          {formatDate(meeting.nextMeetingDate)} · {meetingTopicLabels[meeting.topic]}
        </div>
      </div>
      {meeting.isOverdue ? (
        <div className={styles.badges}>
          <Badge tone="warning">Gecikti</Badge>
        </div>
      ) : null}
    </li>
  )
}

function DateBox({ weekday, day, overdue }: { weekday: string; day: string; overdue: boolean }): ReactNode {
  return (
    <span className={`${styles.dateBox} ${overdue ? styles.dateBoxOverdue : ''}`} aria-hidden="true">
      <span className={styles.dateWeekday}>{weekday}</span>
      <span className={styles.dateDay}>{day}</span>
    </span>
  )
}
