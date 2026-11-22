import { useInfiniteQuery } from '@tanstack/react-query'
import { useState, type ReactNode } from 'react'
import { Pressable, StyleSheet, View } from 'react-native'
import { appointmentsApi } from '../../../api/appointments'
import type { Appointment, AppointmentView } from '../../../api/types'
import { Badge, Card, ChipGroup, EmptyText, LinkButton, LoadMore } from '../../../components/kit'
import { NoteActionDialog } from '../../../components/NoteActionDialog'
import { Alert, AppText, Button, Loading, Screen } from '../../../components/ui'
import { errorText, useAppointmentMutation } from '../../../hooks/mutations'
import { useRefreshOnFocus } from '../../../hooks/useRefreshOnFocus'
import { notePath, openPropose, studentPath } from '../../../lib/advisorNav'
import { appointmentBadge, appointmentSubtitle, formatAppointmentDateTime, formatDayMonth, formatTime } from '../../../lib/appointments'
import { formatLocalDate } from '../../../lib/format'
import { noteFormParams } from '../../../lib/meetingNotes'
import { nextPageParam } from '../../../lib/paging'
import { colors, fontSizes, spacing } from '../../../theme'
import { go } from '../../../lib/nav'

const PAGE_SIZE = 10

const views: { value: AppointmentView; label: string; empty: string; note?: string }[] = [
  { value: 'Pending', label: 'Bekleyen', empty: 'Bekleyen randevu talebi yok.' },
  { value: 'Proposed', label: 'Öneriler', empty: 'Öğrencinin yanıtını bekleyen saat öneriniz yok.' },
  { value: 'Upcoming', label: 'Yaklaşan', empty: 'Yaklaşan randevu yok.' },
  {
    value: 'Outcome',
    label: 'Sonuç bekleyen',
    empty: 'Sonucu işaretlenecek randevu yok.',
    note: 'Saati geçen randevuların görüşmenin yapılıp yapılmadığını işaretleyin.',
  },
  { value: 'Past', label: 'Geçmiş', empty: 'Geçmiş randevu yok.' },
]

type DialogState = { kind: 'reject' | 'cancel'; item: Appointment } | null

const studentName = (item: Appointment) => `${item.studentFirstName} ${item.studentLastName}`

/**
 * Danışmanın randevu yönetimi (rapor F9, Senaryo 3 adım 4; web'deki AdvisorAppointmentsPage). Görünümler sunucuda,
 * yalnızca danışmanın aktif öğrencileriyle hesaplanır; düğmeleri sunucunun bayrakları belirler. Müsait saat
 * düzenleme web'dedir.
 */
export default function AdvisorAppointments() {
  const [view, setView] = useState<AppointmentView>('Pending')
  const [dialog, setDialog] = useState<DialogState>(null)
  const [completed, setCompleted] = useState<Appointment | null>(null)
  const current = views.find((v) => v.value === view) ?? views[0]

  const query = useInfiniteQuery({
    queryKey: ['appointments', view],
    queryFn: ({ pageParam }) => appointmentsApi.list(view, pageParam, PAGE_SIZE),
    initialPageParam: 1,
    getNextPageParam: nextPageParam,
  })
  useRefreshOnFocus(query.refetch)
  const approve = useAppointmentMutation((id: number) => appointmentsApi.approve(id))
  const complete = useAppointmentMutation((id: number) => appointmentsApi.complete(id), setCompleted)
  const noShow = useAppointmentMutation((id: number) => appointmentsApi.noShow(id), () => setCompleted(null))
  const actionError = [approve, complete, noShow].find((m) => m.isError)?.error
  const busy = (mutation: { isPending: boolean; variables?: number }, id: number) => mutation.isPending && mutation.variables === id

  const items = query.data?.pages.flatMap((p) => p.items) ?? []
  const total = query.data?.pages[0]?.totalCount ?? 0

  const actions = (item: Appointment): ReactNode => {
    const name = studentName(item)
    const when = formatAppointmentDateTime(item.date, item.startTime)
    return (
      <>
        {item.canApprove ? (
          <Button title="Onayla" small accessibilityLabel={`Onayla: ${name}, ${when}`} loading={busy(approve, item.id)} onPress={() => approve.mutate(item.id)} />
        ) : null}
        {item.canPropose ? (
          <Button
            title="Başka saat öner"
            small
            variant="secondary"
            accessibilityLabel={`Başka saat öner: ${name}, ${when}`}
            onPress={() =>
              openPropose({ id: item.id, firstName: item.studentFirstName, lastName: item.studentLastName, date: item.date, startTime: item.startTime })
            }
          />
        ) : null}
        {item.canReject ? (
          <Button
            title={item.status === 'Proposed' ? 'Öneriyi geri çek' : 'Reddet'}
            small
            variant="secondary"
            accessibilityLabel={`${item.status === 'Proposed' ? 'Öneriyi geri çek' : 'Reddet'}: ${name}, ${when}`}
            onPress={() => setDialog({ kind: 'reject', item })}
          />
        ) : null}
        {item.canCancel && item.status === 'Approved' ? (
          <Button title="İptal et" small variant="secondary" accessibilityLabel={`İptal et: ${name}, ${when}`} onPress={() => setDialog({ kind: 'cancel', item })} />
        ) : null}
        {item.canMarkOutcome ? (
          item.status === 'Approved' ? (
            <>
              <Button title="Tamamlandı" small accessibilityLabel={`Tamamlandı: ${name}, ${when}`} loading={busy(complete, item.id)} onPress={() => complete.mutate(item.id)} />
              <Button title="Gelmedi" small variant="secondary" accessibilityLabel={`Gelmedi: ${name}, ${when}`} loading={busy(noShow, item.id)} onPress={() => noShow.mutate(item.id)} />
            </>
          ) : (
            <Button
              title={item.status === 'Completed' ? 'Gelmedi olarak düzelt' : 'Tamamlandı olarak düzelt'}
              small
              variant="secondary"
              loading={busy(item.status === 'Completed' ? noShow : complete, item.id)}
              onPress={() => (item.status === 'Completed' ? noShow.mutate(item.id) : complete.mutate(item.id))}
            />
          )
        ) : null}
        {item.status === 'Completed' ? (
          <LinkButton title="Görüşme notu yaz" onPress={() => go({ pathname: notePath(item.studentId), params: noteFormParams(item) })} />
        ) : null}
      </>
    )
  }

  return (
    <Screen inTabs refreshing={query.isRefetching && !query.isFetchingNextPage} onRefresh={() => void query.refetch()}>
      <ChipGroup label="Görünüm" options={views.map(({ value, label }) => ({ value, label }))} value={view} onChange={setView} />
      {current.note ? <EmptyText>{current.note}</EmptyText> : null}
      {actionError ? <Alert>{errorText(actionError, 'İşlem yapılamadı. Lütfen tekrar deneyin.')}</Alert> : null}
      {completed ? (
        <Alert variant="info">
          {studentName(completed)} ile görüşme tamamlandı olarak işaretlendi. Görüşme notunu şimdi yazabilirsiniz.
        </Alert>
      ) : null}
      {completed ? (
        <Button
          title="Görüşme notu yaz"
          onPress={() => go({ pathname: notePath(completed.studentId), params: noteFormParams(completed) })}
        />
      ) : null}
      {query.isError ? <Alert>{errorText(query.error, 'Randevular yüklenemedi.')}</Alert> : null}
      {query.isPending ? <Loading label="Randevular yükleniyor" /> : null}
      {query.data && items.length === 0 ? (
        <Card>
          <EmptyText>{current.empty}</EmptyText>
        </Card>
      ) : null}
      {items.map((item) => (
        <AppointmentCard key={item.id} item={item} showBadge={view === 'Past' || view === 'Upcoming'} actions={actions(item)} />
      ))}
      <LoadMore shown={items.length} total={total} loading={query.isFetchingNextPage} onPress={() => void query.fetchNextPage()} />

      {dialog?.kind === 'reject' ? (
        <RejectDialog item={dialog.item} onClose={() => setDialog(null)} />
      ) : dialog?.kind === 'cancel' ? (
        <CancelDialog item={dialog.item} onClose={() => setDialog(null)} />
      ) : null}
    </Screen>
  )
}

function AppointmentCard({ item, actions, showBadge }: { item: Appointment; actions: ReactNode; showBadge: boolean }) {
  const badge = appointmentBadge(item)
  const name = studentName(item)
  return (
    <Card>
      <View style={styles.top}>
        <Pressable accessibilityRole="button" accessibilityLabel={`Öğrenci: ${name}`} onPress={() => go(studentPath(item.studentId))} hitSlop={6}>
          <AppText weight="semibold" style={styles.name}>
            {name}
          </AppText>
        </Pressable>
        {showBadge || item.status !== 'Pending' ? <Badge tone={badge.tone}>{badge.label}</Badge> : null}
      </View>
      <AppText weight="medium">{formatAppointmentDateTime(item.date, item.startTime)}</AppText>
      <AppText style={styles.secondary}>{appointmentSubtitle(item)}</AppText>
      {item.status === 'Pending' ? <AppText style={styles.muted}>Talep: {formatLocalDate(item.createdAt)}</AppText> : null}
      {item.timeChanged && item.status === 'Proposed' ? (
        <AppText style={styles.muted}>
          İstenen: {formatDayMonth(item.requestedDate)} {formatTime(item.requestedStartTime)} · Önerdiğiniz: {formatDayMonth(item.date)}{' '}
          {formatTime(item.startTime)}
        </AppText>
      ) : null}
      {item.description ? <AppText style={styles.secondary}>Öğrencinin açıklaması: {item.description}</AppText> : null}
      {item.responseNote ? (
        <AppText style={styles.muted}>
          {item.status === 'Cancelled' && item.cancelledByRole === 'Student' ? 'Öğrencinin açıklaması' : 'Notunuz'}: {item.responseNote}
        </AppText>
      ) : null}
      <View style={styles.actions}>{actions}</View>
    </Card>
  )
}

/** Talebi reddet / öneriyi geri çek: açıklama isteğe bağlı (web'le aynı). */
function RejectDialog({ item, onClose }: { item: Appointment; onClose: () => void }) {
  const mutation = useAppointmentMutation((note: string | null) => appointmentsApi.reject(item.id, note), onClose)
  const proposed = item.status === 'Proposed'
  return (
    <NoteActionDialog
      title={proposed ? 'Öneriyi geri çek' : 'Talebi reddet'}
      description={`${studentName(item)} · ${formatAppointmentDateTime(item.date, item.startTime)}. Talep reddedilecek.`}
      confirmLabel="Reddet"
      noteLabel="Öğrenciye açıklama"
      pending={mutation.isPending}
      error={mutation.error}
      onConfirm={(note) => mutation.mutate(note)}
      onClose={onClose}
    />
  )
}

/** Onaylanmış randevuyu iptal: öğrenciye açıklama zorunlu (web'le aynı). */
function CancelDialog({ item, onClose }: { item: Appointment; onClose: () => void }) {
  const mutation = useAppointmentMutation((note: string | null) => appointmentsApi.cancel(item.id, note), onClose)
  return (
    <NoteActionDialog
      title="Randevuyu iptal et"
      description={`${studentName(item)} · ${formatAppointmentDateTime(item.date, item.startTime)} randevusu iptal edilecek.`}
      confirmLabel="İptal et"
      noteLabel="Öğrenciye açıklama"
      noteRequired
      requiredMessage="Öğrenciye bir açıklama yazın."
      pending={mutation.isPending}
      error={mutation.error}
      onConfirm={(note) => mutation.mutate(note)}
      onClose={onClose}
    />
  )
}

const styles = StyleSheet.create({
  top: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between', gap: spacing.sm, flexWrap: 'wrap' },
  name: { fontSize: fontSizes.lg, color: colors.primary },
  secondary: { fontSize: fontSizes.md, color: colors.textSecondary },
  muted: { fontSize: fontSizes.sm, color: colors.textMuted },
  actions: { flexDirection: 'row', flexWrap: 'wrap', gap: spacing.sm, alignItems: 'center' },
})
