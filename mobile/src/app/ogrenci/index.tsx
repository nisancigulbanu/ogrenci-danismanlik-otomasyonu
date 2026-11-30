import { useQuery } from '@tanstack/react-query'
import { StyleSheet, View } from 'react-native'
import { appointmentsApi } from '../../api/appointments'
import { dashboardApi } from '../../api/dashboard'
import { infoFormsApi } from '../../api/infoForms'
import type { SharedNote, StudentAcademicSummary, StudentDashboard, StudentDashboardAppointment } from '../../api/types'
import { paths } from '../../auth/paths'
import { AdvisorCard, Badge, Card, DateBox, EmptyText, LinkButton, ObsPanel, StatTile, SubTitle } from '../../components/kit'
import { SharedNoteEntry } from '../../components/SharedNoteEntry'
import { Alert, AppText, Button, Loading, Screen } from '../../components/ui'
import { errorText, useAppointmentMutation } from '../../hooks/mutations'
import { useRefreshOnFocus } from '../../hooks/useRefreshOnFocus'
import { appointmentSubtitle, formatDayLong, formatTime } from '../../lib/appointments'
import { formatGpa, formatLongDateWithWeekday } from '../../lib/format'
import { absenceText, homeSummary, mandatoryNote } from '../../lib/studentHome'
import { colors, fontSizes, spacing } from '../../theme'
import { go } from '../../lib/nav'

/**
 * Öğrenci ana sayfası (rapor Bölüm 12 mobil: danışman bilgisi, yaklaşan randevu, akademik özet; web'deki
 * StudentHomePage). Tüm veri tek istekte gelir; uyarılar, GANO eşiği ve danışmanın takip bilgisi bu yanıtta hiç yoktur
 * (K-20, K-34). Sıra dar ekrandaki gibidir: önce yapılacak işler (randevular, belgeler), sonra akademik özet ve notlar.
 */
export default function StudentHome() {
  const query = useQuery({ queryKey: ['student-dashboard'], queryFn: dashboardApi.student })
  useRefreshOnFocus(query.refetch)

  if (query.isPending) {
    return <Loading label="Ana sayfa yükleniyor" />
  }
  if (query.isError) {
    return (
      <Screen inTabs refreshing={query.isRefetching} onRefresh={() => void query.refetch()}>
        <Alert>{errorText(query.error, 'Ana sayfa yüklenemedi.')}</Alert>
        <Button title="Tekrar dene" variant="secondary" onPress={() => void query.refetch()} />
      </Screen>
    )
  }
  return (
    <Screen inTabs refreshing={query.isRefetching} onRefresh={() => void query.refetch()}>
      <Home data={query.data} />
    </Screen>
  )
}

function Home({ data }: { data: StudentDashboard }) {
  return (
    <>
      <View style={styles.header}>
        <AppText weight="semibold" style={styles.title} accessibilityRole="header">
          Hoş geldiniz, {data.firstName}
        </AppText>
        <AppText style={styles.muted}>{formatLongDateWithWeekday(data.today)}</AppText>
        <AppText style={styles.summary}>{homeSummary(data)}</AppText>
      </View>

      {data.advisor ? (
        <AdvisorCard
          advisor={data.advisor}
          actions={<Button title="Randevu talep et" small onPress={() => go(paths.studentNewAppointment)} />}
        />
      ) : (
        <Alert variant="info">Henüz atanmış bir danışmanınız yok. Danışmanınız atandığında bilgileri burada görünür.</Alert>
      )}

      <AppointmentsCard data={data} />
      <DocumentsCard corrections={data.documentCorrectionCount} pending={data.documentPendingCount} />
      <InfoFormCard />
      <AcademicSummary academic={data.academic} />
      <SharedNotesCard notes={data.sharedNotes} total={data.sharedNoteCount} />
    </>
  )
}

/** Yaklaşan randevu ve danışmanın önerdiği saatler; öneri buradan kabul edilir, reddetmek Randevularım'dadır (K-75). */
function AppointmentsCard({ data }: { data: StudentDashboard }) {
  const accept = useAppointmentMutation((id: number) => appointmentsApi.accept(id))
  const next = data.nextAppointment
  return (
    <Card title="Randevularım" actions={<LinkButton title="Tümünü gör" onPress={() => go(paths.studentAppointments)} />}>
      {accept.isError ? <Alert>{errorText(accept.error, 'Öneri kabul edilemedi.')}</Alert> : null}

      <SubTitle>Yaklaşan randevu</SubTitle>
      {next ? <AppointmentRow appointment={next} /> : <EmptyText>Onaylanmış yaklaşan randevunuz yok.</EmptyText>}
      {data.upcomingCount > 1 ? <EmptyText>{data.upcomingCount - 1} randevu daha</EmptyText> : null}

      {data.proposals.length > 0 ? (
        <>
          <SubTitle>Yanıtınızı bekleyen saat önerileri</SubTitle>
          {data.proposals.map((p) => (
            <View key={p.id} style={styles.proposal}>
              <AppText weight="semibold">
                Önerilen saat: {formatDayLong(p.date)}, {formatTime(p.startTime)}
              </AppText>
              <AppText style={styles.muted}>{appointmentSubtitle(p)}</AppText>
              <View style={styles.row}>
                <Button
                  title="Kabul et"
                  small
                  accessibilityLabel={`Kabul et: ${formatDayLong(p.date)}, ${formatTime(p.startTime)}`}
                  loading={accept.isPending && accept.variables === p.id}
                  onPress={() => accept.mutate(p.id)}
                />
                <LinkButton title="Randevularım'da yanıtla" onPress={() => go(paths.studentAppointments)} />
              </View>
            </View>
          ))}
          {data.proposedCount > data.proposals.length ? (
            <LinkButton title={`${data.proposedCount - data.proposals.length} öneri daha`} onPress={() => go(paths.studentAppointments)} />
          ) : null}
        </>
      ) : null}

      {data.pendingRequestCount > 0 ? (
        <EmptyText>Danışmanınızın yanıtını bekleyen {data.pendingRequestCount} talebiniz var.</EmptyText>
      ) : null}
    </Card>
  )
}

function AppointmentRow({ appointment }: { appointment: StudentDashboardAppointment }) {
  return (
    <View style={styles.appointment} accessible accessibilityLabel={`${formatDayLong(appointment.date)}, ${formatTime(appointment.startTime)}, ${appointmentSubtitle(appointment)}, onaylandı`}>
      <DateBox date={appointment.date} />
      <View style={styles.flex}>
        <AppText weight="semibold">{formatTime(appointment.startTime)}</AppText>
        <AppText style={styles.muted}>{appointmentSubtitle(appointment)}</AppText>
      </View>
      <Badge tone="success">Onaylandı</Badge>
    </View>
  )
}

/** Bilgi formu (5.4): doldurulmadıysa hatırlatma, doldurulduysa düzenleme bağlantısı. Sekme yerine buradan açılır. */
function InfoFormCard() {
  const query = useQuery({ queryKey: ['info-form', 'mine'], queryFn: infoFormsApi.getMine })
  // İstek başarısız olursa ana sayfa etkilenmesin diye kart gösterilmez
  if (!query.data) return null
  const filled = query.data.fields !== null
  return (
    <Card
      title="Bilgi formum"
      actions={<LinkButton title={filled ? 'Görüntüle / düzenle' : 'Formu doldur'} onPress={() => go(paths.studentInfoForm)} />}
    >
      {filled ? (
        <EmptyText>Formunuz gönderildi. Bilgileriniz değişirse formu güncelleyin.</EmptyText>
      ) : (
        <Alert variant="info">Danışmanlık bilgi formunuzu henüz doldurmadınız.</Alert>
      )}
    </Card>
  )
}

/** Belge durumu yalnızca sayı olarak; ayrıntı ve düzeltilmiş sürüm gönderme Belgelerim'dedir. */
function DocumentsCard({ corrections, pending }: { corrections: number; pending: number }) {
  return (
    <Card title="Belgelerim" actions={<LinkButton title="Belgelerime git" onPress={() => go(paths.studentDocuments)} />}>
      {corrections === 0 && pending === 0 ? <EmptyText>İşlem bekleyen belgeniz yok.</EmptyText> : null}
      {corrections > 0 ? (
        <View style={styles.status}>
          <Badge tone="warning">Düzeltme istendi</Badge>
          <AppText style={styles.statusText}>{corrections} belge için düzeltilmiş sürüm göndermeniz bekleniyor.</AppText>
        </View>
      ) : null}
      {pending > 0 ? (
        <View style={styles.status}>
          <Badge>İnceleniyor</Badge>
          <AppText style={styles.statusText}>{pending} belgeniz danışmanınızın incelemesini bekliyor.</AppText>
        </View>
      ) : null}
    </Card>
  )
}

/** OBİS verisi: gri panel. GANO nötr gösterilir (eşik öğrenciye dönmez); yalnızca devamsızlığı sınıra yakın dersler vurgulanır. */
function AcademicSummary({ academic }: { academic: StudentAcademicSummary }) {
  return (
    <ObsPanel title="Akademik özet" lastSyncedAt={academic.obisLastSyncedAt}>
      <View style={styles.tiles}>
        <StatTile label="GANO" value={formatGpa(academic.gpa)} />
        <StatTile label="Son dönem" value={formatGpa(academic.lastTermGpa)} />
        <StatTile label="AKTS" value={academic.totalEcts} suffix={`/ ${academic.graduationEcts}`} />
        <StatTile
          label="Geçilen zorunlu ders"
          value={academic.hasCurriculum ? academic.mandatoryPassed : '—'}
          suffix={academic.hasCurriculum ? `/ ${academic.mandatoryCount}` : undefined}
        />
      </View>
      <EmptyText>{mandatoryNote(academic)}</EmptyText>

      <SubTitle>
        {academic.currentTermLabel ? `Bu dönem aldığınız dersler (${academic.currentTermLabel})` : 'Bu dönem aldığınız dersler'}
      </SubTitle>
      {academic.currentCourses.length === 0 ? <EmptyText>Bu dönem ders kaydınız yok.</EmptyText> : null}
      {academic.currentCourses.map((course) => (
        <View key={course.code} style={styles.course}>
          <View style={styles.courseTop}>
            <AppText weight="semibold" style={styles.flex}>
              {course.name}
            </AppText>
            {course.isRepeat ? <Badge>Tekrar</Badge> : null}
          </View>
          <AppText style={styles.muted}>
            {course.code} · {course.ects} AKTS
          </AppText>
          <View style={styles.row}>
            <AppText style={course.absenceNearLimit ? styles.warningText : styles.secondary}>Devamsızlık: {absenceText(course)}</AppText>
            {course.absenceNearLimit ? <Badge tone="warning">Sınıra yakın</Badge> : null}
          </View>
        </View>
      ))}
      <EmptyText>Toplam {academic.currentTermEcts} AKTS. Devamsızlık sınırı derse göre OBİS'ten gelir.</EmptyText>
    </ObsPanel>
  )
}

/** Kendisiyle paylaşılan son notlar; tamamı ayrı ekranda (sayfalı). */
function SharedNotesCard({ notes, total }: { notes: SharedNote[]; total: number }) {
  return (
    <Card
      title="Görüşme notları"
      actions={total > 0 ? <LinkButton title={`Tüm notlar (${total})`} onPress={() => go(paths.studentNotes)} /> : undefined}
    >
      {notes.length === 0 ? <EmptyText>Danışmanınızın sizinle paylaştığı bir görüşme notu yok.</EmptyText> : null}
      {notes.map((note, i) => (
        <SharedNoteEntry key={note.id} note={note} last={i === notes.length - 1} />
      ))}
      <EmptyText>Yalnızca danışmanınızın sizinle paylaştığı notlar görünür.</EmptyText>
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
  row: { flexDirection: 'row', alignItems: 'center', flexWrap: 'wrap', gap: spacing.md },
  proposal: { gap: spacing.xs, paddingTop: spacing.sm, borderTopWidth: 1, borderTopColor: colors.divider },
  appointment: { flexDirection: 'row', alignItems: 'center', gap: spacing.md },
  status: { gap: spacing.xs },
  statusText: { fontSize: fontSizes.md, color: colors.textSecondary },
  tiles: { flexDirection: 'row', flexWrap: 'wrap', gap: spacing.sm },
  course: { gap: 2, paddingVertical: spacing.sm, borderTopWidth: 1, borderTopColor: colors.border },
  courseTop: { flexDirection: 'row', alignItems: 'center', gap: spacing.sm },
})
