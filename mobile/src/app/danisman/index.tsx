import { useQuery } from '@tanstack/react-query'
import { Pressable, StyleSheet, View } from 'react-native'
import { appointmentsApi } from '../../api/appointments'
import { dashboardApi } from '../../api/dashboard'
import type { AdvisorDashboard, DashboardAppointment, DashboardStudent, PlannedMeeting } from '../../api/types'
import { paths } from '../../auth/paths'
import { Badge, Card, DateBox, EmptyText, LinkButton, StatTile } from '../../components/kit'
import { Alert, AppText, Button, Loading, Screen } from '../../components/ui'
import { errorText, useAppointmentMutation } from '../../hooks/mutations'
import { useNotificationSummary } from '../../hooks/notifications'
import { useRefreshOnFocus } from '../../hooks/useRefreshOnFocus'
import { appointmentSubtitle, formatDayLong, formatTime } from '../../lib/appointments'
import { openPropose, studentPath } from '../../lib/advisorNav'
import { attentionReasons, classYearRange, dashboardSummary, oldestPendingNote, studentBadge } from '../../lib/dashboard'
import { formatDate, formatLongDateWithWeekday, meetingTopicLabels } from '../../lib/format'
import { colors, fontSizes, spacing } from '../../theme'
import { go } from '../../lib/nav'

/**
 * Danışman ana sayfası (tasarım 4, rapor Senaryo 1; web'deki AdvisorPanelPage). Tüm sayılar ve listeler sunucuda,
 * danışmanın aktif öğrencileriyle sınırlı hesaplanır. Sıra mobilde yapılacak işler önce: bekleyen talepler, dikkat
 * gerektiren öğrenciler, sonra yaklaşan randevular ve planlanan görüşmeler.
 */
export default function AdvisorHome() {
  const query = useQuery({ queryKey: ['advisor-dashboard'], queryFn: dashboardApi.advisor })
  useRefreshOnFocus(query.refetch)

  if (query.isPending) return <Loading label="Panel yükleniyor" />
  if (query.isError) {
    return (
      <Screen inTabs refreshing={query.isRefetching} onRefresh={() => void query.refetch()}>
        <Alert>{errorText(query.error, 'Panel yüklenemedi.')}</Alert>
        <Button title="Tekrar dene" variant="secondary" onPress={() => void query.refetch()} />
      </Screen>
    )
  }
  return (
    <Screen inTabs refreshing={query.isRefetching} onRefresh={() => void query.refetch()}>
      <Dashboard data={query.data} />
    </Screen>
  )
}

function Dashboard({ data }: { data: AdvisorDashboard }) {
  return (
    <>
      <View style={styles.header}>
        <AppText weight="semibold" style={styles.title} accessibilityRole="header">
          Hoş geldiniz, {data.advisorFirstName} Hoca
        </AppText>
        <AppText style={styles.muted}>{formatLongDateWithWeekday(data.today)}</AppText>
        <AppText style={styles.summary}>{dashboardSummary(data)}</AppText>
      </View>

      <View style={styles.tiles}>
        <StatTile label="Danışmanlıktaki öğrenci" value={data.studentCount} note={classYearRange(data.minClassYear, data.maxClassYear)} obs />
        <StatTile
          label="Dikkat gerektiren öğrenci"
          value={data.attentionCount}
          warning={data.attentionCount > 0}
          note={attentionReasons(data)}
        />
        <StatTile label="Bekleyen randevu talebi" value={data.pendingRequestCount} note={oldestPendingNote(data.oldestPendingCreatedAt, data.today)} />
        <StatTile
          label="Takip bekleyen öğrenci"
          value={data.followUpCount}
          note={data.overdueFollowUpCount > 0 ? `${data.overdueFollowUpCount} görüşme gecikti` : 'Gecikmiş görüşme yok'}
        />
      </View>

      <PendingRequestsCard requests={data.pendingRequests} total={data.pendingRequestCount} />
      <AttentionCard students={data.attentionStudents} total={data.attentionCount} />
      <DocumentsCard />
      <UpcomingCard appointments={data.upcomingAppointments} total={data.upcomingCount} />
      <PlannedMeetingsCard meetings={data.plannedMeetings} total={data.plannedCount} />
    </>
  )
}

/** Tasarım 4: "Bekleyen talepler"; onay ve başka saat önerisi doğrudan buradan yapılabilir. */
function PendingRequestsCard({ requests, total }: { requests: DashboardAppointment[]; total: number }) {
  const approve = useAppointmentMutation((id: number) => appointmentsApi.approve(id))
  return (
    <Card title="Bekleyen talepler">
      {approve.isError ? <Alert>{errorText(approve.error, 'Talep onaylanamadı.')}</Alert> : null}
      {requests.length === 0 ? <EmptyText>Bekleyen randevu talebi yok.</EmptyText> : null}
      {requests.map((r) => {
        const name = `${r.firstName} ${r.lastName}`
        return (
          <View key={r.id} style={styles.request}>
            <LinkButton title={name} onPress={() => go(studentPath(r.studentId))} accessibilityLabel={`Öğrenci: ${name}`} />
            <AppText style={styles.secondary}>
              {formatDayLong(r.date)}, {formatTime(r.startTime)} · {appointmentSubtitle(r)}
            </AppText>
            <View style={styles.row}>
              <Button
                title="Onayla"
                small
                accessibilityLabel={`Onayla: ${name}`}
                loading={approve.isPending && approve.variables === r.id}
                onPress={() => approve.mutate(r.id)}
              />
              <Button title="Başka saat öner" small variant="secondary" accessibilityLabel={`Başka saat öner: ${name}`} onPress={() => openPropose(r)} />
            </View>
          </View>
        )
      })}
      {total > requests.length ? (
        <LinkButton title={`${total - requests.length} talep daha`} onPress={() => go(paths.advisorAppointments)} />
      ) : null}
    </Card>
  )
}

function AttentionCard({ students, total }: { students: DashboardStudent[]; total: number }) {
  return (
    <Card
      title="Dikkat gerektiren öğrenciler"
      actions={
        total > 0 ? (
          <LinkButton
            title={`Tümünü gör${total > students.length ? ` (${total})` : ''}`}
            onPress={() => go(`${paths.advisorStudents}?durum=dikkat`)}
          />
        ) : undefined
      }
    >
      {students.length === 0 ? <EmptyText>Dikkat gerektiren öğrenci yok.</EmptyText> : null}
      {students.map((s) => (
        <AttentionRow key={s.id} student={s} />
      ))}
    </Card>
  )
}

function AttentionRow({ student }: { student: DashboardStudent }) {
  const name = `${student.firstName} ${student.lastName}`
  const badge = studentBadge(student)
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityLabel={`${name}, ${badge.fullText}`}
      onPress={() => go(studentPath(student.id))}
      style={({ pressed }) => [styles.listRow, pressed && styles.pressed]}
    >
      <AppText weight="semibold">{name}</AppText>
      <AppText style={styles.muted}>
        {student.studentNumber} · {student.classYear}. sınıf ·{' '}
        {student.lastMeetingDate ? `Son görüşme ${formatDate(student.lastMeetingDate)}` : 'Görüşme yok'}
      </AppText>
      <View style={styles.row}>
        <Badge tone={badge.tone}>{badge.label}</Badge>
        {badge.extraCount > 0 ? <Badge>+{badge.extraCount}</Badge> : null}
      </View>
      {student.requiresFollowUp ? <FollowUpReason reason={student.followUpReason} /> : null}
    </Pressable>
  )
}

/** Takip nedeni (8.1): iki satırda kısaltılır, tamamı öğrenci detayında görünür. */
function FollowUpReason({ reason }: { reason?: string | null }) {
  return (
    <AppText style={styles.secondary} numberOfLines={2}>
      Takip nedeni: {reason ?? 'Belirtilmemiş'}
    </AppText>
  )
}

/** İncelenmeyi bekleyen belgeler: sayı bildirim özetinden gelir (menü rozetiyle aynı kaynak). */
function DocumentsCard() {
  const summary = useNotificationSummary()
  const pending = summary.data?.pendingDocumentCount ?? 0
  return (
    <Card title="Belgeler" actions={<LinkButton title="Belgelere git" onPress={() => go(paths.advisorDocuments)} />}>
      {pending > 0 ? (
        <View style={styles.row}>
          <Badge tone="warning">İnceleme bekliyor</Badge>
          <AppText style={styles.secondary}>{pending} belge incelemenizi bekliyor.</AppText>
        </View>
      ) : (
        <EmptyText>İncelenmeyi bekleyen belge yok.</EmptyText>
      )}
    </Card>
  )
}

function UpcomingCard({ appointments, total }: { appointments: DashboardAppointment[]; total: number }) {
  return (
    <Card title="Yaklaşan randevular" actions={<LinkButton title="Tümünü gör" onPress={() => go(paths.advisorAppointments)} />}>
      {appointments.length === 0 ? <EmptyText>Yaklaşan randevu yok.</EmptyText> : null}
      {appointments.map((a) => {
        const name = `${a.firstName} ${a.lastName}`
        return (
          <Pressable
            key={a.id}
            accessibilityRole="button"
            accessibilityLabel={`${formatDayLong(a.date)}, ${formatTime(a.startTime)}, ${name}, ${appointmentSubtitle(a)}`}
            onPress={() => go(studentPath(a.studentId))}
            style={({ pressed }) => [styles.appointment, pressed && styles.pressed]}
          >
            <DateBox date={a.date} />
            <View style={styles.flex}>
              <AppText weight="semibold">
                {formatTime(a.startTime)} · {name}
              </AppText>
              <AppText style={styles.muted}>{appointmentSubtitle(a)}</AppText>
            </View>
          </Pressable>
        )
      })}
      {total > appointments.length ? <EmptyText>{total - appointments.length} randevu daha</EmptyText> : null}
    </Card>
  )
}

function PlannedMeetingsCard({ meetings, total }: { meetings: PlannedMeeting[]; total: number }) {
  return (
    <Card title="Planlanan görüşmeler">
      {meetings.length === 0 ? <EmptyText>Planlanmış görüşme yok.</EmptyText> : null}
      {meetings.map((m) => {
        const name = `${m.firstName} ${m.lastName}`
        return (
          <Pressable
            key={m.studentId}
            accessibilityRole="button"
            accessibilityLabel={`${name}, ${formatDate(m.nextMeetingDate)}${m.isOverdue ? ', gecikti' : ''}`}
            onPress={() => go(studentPath(m.studentId))}
            style={({ pressed }) => [styles.listRow, pressed && styles.pressed]}
          >
            <AppText weight="semibold">{name}</AppText>
            <View style={styles.row}>
              <AppText style={m.isOverdue ? styles.warningText : styles.secondary}>{formatDate(m.nextMeetingDate)}</AppText>
              {m.isOverdue ? <Badge tone="warning">Gecikti</Badge> : null}
              <Badge tone="info">{meetingTopicLabels[m.topic]}</Badge>
            </View>
            <FollowUpReason reason={m.followUpReason} />
          </Pressable>
        )
      })}
      {total > meetings.length ? <EmptyText>{total - meetings.length} görüşme daha</EmptyText> : null}
      <EmptyText>Görüşme notlarındaki takip tarihlerinden.</EmptyText>
    </Card>
  )
}

const styles = StyleSheet.create({
  flex: { flex: 1 },
  header: { gap: spacing.xs },
  title: { fontSize: fontSizes.page },
  summary: { fontSize: fontSizes.md, color: colors.textSecondary },
  muted: { fontSize: fontSizes.sm, color: colors.textMuted },
  secondary: { fontSize: fontSizes.md, color: colors.textSecondary },
  warningText: { fontSize: fontSizes.md, color: colors.warning },
  tiles: { flexDirection: 'row', flexWrap: 'wrap', gap: spacing.sm },
  row: { flexDirection: 'row', alignItems: 'center', flexWrap: 'wrap', gap: spacing.sm },
  request: { gap: spacing.xs, paddingTop: spacing.sm, borderTopWidth: 1, borderTopColor: colors.divider },
  listRow: { gap: 2, paddingVertical: spacing.sm, borderTopWidth: 1, borderTopColor: colors.divider },
  appointment: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, paddingVertical: spacing.xs },
  pressed: { opacity: 0.7 },
})
