import { useQuery } from '@tanstack/react-query'
import { Lock } from 'lucide-react'
import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { ApiError } from '../../api/client'
import { dashboardApi } from '../../api/dashboard'
import type { AdvisorDashboard, DashboardStudent, PlannedMeeting } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Avatar } from '../../components/Avatar'
import { Badge } from '../../components/Badge'
import { Card } from '../../components/Card'
import { PageHeader } from '../../components/PageHeader'
import { Spinner } from '../../components/Spinner'
import { attentionReasons, classYearRange, dashboardSummary, studentBadge } from '../../lib/dashboard'
import { calendarBoxParts, formatDate, formatLongDateWithWeekday, meetingTopicLabels } from '../../lib/format'
import styles from './AdvisorPanelPage.module.css'

/**
 * Danışman paneli (tasarım: "4 · Danışman paneli.png", rapor Senaryo 1).
 * Randevu sistemi (3.1) gelene kadar sağ sütunda görüşme notlarındaki takip tarihleri gösterilir; mesajlaşma askıda (K-15).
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
          label="Takip bekleyen öğrenci"
          value={data.followUpCount}
          note={data.overdueFollowUpCount > 0 ? `${data.overdueFollowUpCount} görüşme gecikti` : 'Gecikmiş görüşme yok'}
        />
      </div>

      <div className={styles.columns}>
        <AttentionCard students={data.attentionStudents} total={data.attentionCount} />
        <PlannedMeetingsCard meetings={data.plannedMeetings} total={data.plannedCount} />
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
      <p className={styles.note}>Görüşme notlarındaki takip tarihlerinden. Randevu sistemi eklenince burada randevular da görünecek.</p>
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
