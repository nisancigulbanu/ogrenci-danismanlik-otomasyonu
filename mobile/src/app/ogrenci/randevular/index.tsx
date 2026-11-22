import { useInfiniteQuery } from '@tanstack/react-query'
import { router, useLocalSearchParams } from 'expo-router'
import { useState } from 'react'
import { StyleSheet, View } from 'react-native'
import { appointmentsApi } from '../../../api/appointments'
import type { Appointment } from '../../../api/types'
import { paths } from '../../../auth/paths'
import { Badge, Card, Dialog, DialogActions, EmptyText, LoadMore, TextArea } from '../../../components/kit'
import { Alert, AppText, Button, Loading, Screen } from '../../../components/ui'
import { errorText, useAppointmentMutation } from '../../../hooks/mutations'
import { useRefreshOnFocus } from '../../../hooks/useRefreshOnFocus'
import { appointmentBadge, formatAppointmentDateTime, formatDayMonth, formatTime, responseNoteLabel } from '../../../lib/appointments'
import { meetingTopicLabels, meetingTypeLabels } from '../../../lib/format'
import { nextPageParam } from '../../../lib/paging'
import { colors, fontSizes, spacing } from '../../../theme'

const PAGE_SIZE = 10
const NOTE_MAX = 500

/**
 * Randevularım (web'deki "Taleplerim"): tüm talepler ve randevular, en yeni tarih önce. "Kabul et" ve "İptal et"
 * düğmelerini sunucunun yetki bayrakları (canAccept, canCancel) belirler.
 */
export default function StudentAppointments() {
  const { gonderildi } = useLocalSearchParams<{ gonderildi?: string }>()
  const [cancelling, setCancelling] = useState<Appointment | null>(null)
  const query = useInfiniteQuery({
    queryKey: ['appointments', 'All'],
    queryFn: ({ pageParam }) => appointmentsApi.list('All', pageParam, PAGE_SIZE),
    initialPageParam: 1,
    getNextPageParam: nextPageParam,
  })
  const accept = useAppointmentMutation((id: number) => appointmentsApi.accept(id))
  useRefreshOnFocus(query.refetch)

  if (query.isPending) return <Loading label="Talepler yükleniyor" />
  const items = query.data?.pages.flatMap((p) => p.items) ?? []
  const total = query.data?.pages[0]?.totalCount ?? 0

  return (
    <Screen inTabs refreshing={query.isRefetching && !query.isFetchingNextPage} onRefresh={() => void query.refetch()}>
      <Button title="Randevu talep et" onPress={() => router.push(paths.studentNewAppointment)} />
      {gonderildi === '1' ? <Alert variant="info">Talebiniz danışmanınıza iletildi. Yanıtlanınca bildirim alırsınız.</Alert> : null}
      {accept.isError ? <Alert>{errorText(accept.error, 'Önerilen saat kabul edilemedi.')}</Alert> : null}
      {query.isError ? <Alert>{errorText(query.error, 'Talepler yüklenemedi.')}</Alert> : null}

      {items.length === 0 && !query.isError ? (
        <Card>
          <EmptyText>Henüz randevu talebiniz yok.</EmptyText>
        </Card>
      ) : null}
      {items.map((item) => (
        <AppointmentCard
          key={item.id}
          item={item}
          accepting={accept.isPending && accept.variables === item.id}
          onAccept={() => accept.mutate(item.id)}
          onCancel={() => setCancelling(item)}
        />
      ))}
      <LoadMore shown={items.length} total={total} loading={query.isFetchingNextPage} onPress={() => void query.fetchNextPage()} />

      {cancelling ? <CancelDialog item={cancelling} onClose={() => setCancelling(null)} /> : null}
    </Screen>
  )
}

function AppointmentCard({
  item,
  accepting,
  onAccept,
  onCancel,
}: {
  item: Appointment
  accepting: boolean
  onAccept: () => void
  onCancel: () => void
}) {
  const badge = appointmentBadge(item)
  const when = formatAppointmentDateTime(item.date, item.startTime)
  return (
    <Card>
      <View style={styles.top}>
        <AppText weight="semibold" style={styles.when}>
          {when}
        </AppText>
        <Badge tone={badge.tone}>{badge.label}</Badge>
      </View>
      <AppText style={styles.secondary}>
        {meetingTopicLabels[item.topic]} · {meetingTypeLabels[item.meetingType]}
      </AppText>
      {item.timeChanged && item.status === 'Proposed' ? (
        <AppText style={styles.note}>
          İstediğiniz: {formatDayMonth(item.requestedDate)} {formatTime(item.requestedStartTime)} · Önerilen: {formatDayMonth(item.date)}{' '}
          {formatTime(item.startTime)}
        </AppText>
      ) : null}
      {item.responseNote ? (
        <AppText style={styles.note}>
          {responseNoteLabel(item)}: {item.responseNote}
        </AppText>
      ) : null}
      {item.canAccept || item.canCancel ? (
        <View style={styles.actions}>
          {item.canAccept ? (
            <Button title="Kabul et" small accessibilityLabel={`Kabul et: ${when}`} loading={accepting} onPress={onAccept} />
          ) : null}
          {item.canCancel ? (
            <Button title="İptal et" small variant="secondary" accessibilityLabel={`İptal et: ${when}`} onPress={onCancel} />
          ) : null}
        </View>
      ) : null}
    </Card>
  )
}

/** Açıklamalı iptal (web'deki NoteActionDialog): açıklama isteğe bağlıdır, danışmana iletilir. */
function CancelDialog({ item, onClose }: { item: Appointment; onClose: () => void }) {
  const [note, setNote] = useState('')
  const mutation = useAppointmentMutation((text: string | null) => appointmentsApi.cancel(item.id, text), onClose)
  return (
    <Dialog title="Talebi iptal et" onClose={onClose}>
      {mutation.isError ? <Alert>{errorText(mutation.error, 'İşlem yapılamadı. Lütfen tekrar deneyin.')}</Alert> : null}
      <AppText style={styles.secondary}>
        {formatAppointmentDateTime(item.date, item.startTime)} tarihli {item.status === 'Approved' ? 'randevunuz' : 'talebiniz'} iptal
        edilecek.
      </AppText>
      <TextArea label="Danışmanınıza açıklama (isteğe bağlı)" maxLength={NOTE_MAX} value={note} onChangeText={setNote} />
      <DialogActions
        confirmLabel="İptal et"
        onCancel={onClose}
        onConfirm={() => mutation.mutate(note.trim() || null)}
        loading={mutation.isPending}
      />
    </Dialog>
  )
}

const styles = StyleSheet.create({
  top: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between', gap: spacing.sm, flexWrap: 'wrap' },
  when: { fontSize: fontSizes.lg },
  secondary: { fontSize: fontSizes.md, color: colors.textSecondary },
  note: { fontSize: fontSizes.sm, color: colors.textMuted },
  actions: { flexDirection: 'row', gap: spacing.sm, flexWrap: 'wrap' },
})
