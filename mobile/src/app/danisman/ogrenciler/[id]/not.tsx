import { useQuery, useQueryClient, type InfiniteData } from '@tanstack/react-query'
import { router, Stack, useLocalSearchParams } from 'expo-router'
import { useState } from 'react'
import { StyleSheet, View } from 'react-native'
import { alertsApi } from '../../../../api/alerts'
import { meetingNotesApi } from '../../../../api/meetingNotes'
import type { MeetingNote, MeetingNoteList, MeetingTopic, MeetingType } from '../../../../api/types'
import { Card, Checkbox, ChipGroup, DateField, TextArea } from '../../../../components/kit'
import { Alert, AppText, Button, Screen, TextField } from '../../../../components/ui'
import { errorText, useNoteMutation } from '../../../../hooks/mutations'
import { describeAlert } from '../../../../lib/alerts'
import { futureQuickDates, pastQuickDates } from '../../../../lib/dateInput'
import { meetingTopicLabels, meetingTypeLabels, todayIsoDate } from '../../../../lib/format'
import {
  DECISION_MAX,
  FOLLOW_UP_REASON_MAX,
  initialNoteState,
  NEXT_STEP_MAX,
  noteInitialValuesFrom,
  SUMMARY_MAX,
  TOPIC_TITLE_MAX,
  toNoteRequest,
  validateMeetingNote,
  type NoteFieldErrors,
  type NoteFormState,
} from '../../../../lib/meetingNotes'
import { colors, fontSizes, spacing } from '../../../../theme'

const typeOptions = (Object.keys(meetingTypeLabels) as MeetingType[]).map((t) => ({ value: t, label: meetingTypeLabels[t] }))
const topicOptions = (Object.keys(meetingTopicLabels) as MeetingTopic[]).map((t) => ({ value: t, label: meetingTopicLabels[t] }))

/**
 * Görüşme notu ekleme/düzenleme (rapor Senaryo 2 adım 3–5; web'deki MeetingNoteDialog). notId verilirse düzenleme
 * yapılır: not, öğrenci detayında yüklenen not listesinden alınır. Kurallar lib/meetingNotes'tadır; asıl kontrol
 * sunucudadır. Kaydedince öğrenci detayına dönülür.
 */
export default function MeetingNoteForm() {
  const params = useLocalSearchParams<{ id: string; notId?: string; tarih?: string; tur?: string; konu?: string; baslik?: string }>()
  const studentId = Number(params.id)
  const queryClient = useQueryClient()

  let note: MeetingNote | undefined
  if (params.notId) {
    const cached = queryClient.getQueryData<InfiniteData<MeetingNoteList>>(['meeting-notes', studentId])
    note = cached?.pages.flatMap((p) => p.items).find((n) => n.id === Number(params.notId))
    if (!note) {
      return (
        <Screen inTabs>
          <Stack.Screen options={{ title: 'Görüşme notu' }} />
          <Alert>Not bulunamadı. Öğrenci detayından yeniden açın.</Alert>
          <Button title="Geri dön" variant="secondary" onPress={() => router.back()} />
        </Screen>
      )
    }
  }
  return <NoteForm key={note?.id ?? 'new'} studentId={studentId} note={note} params={params} />
}

function NoteForm({
  studentId,
  note,
  params,
}: {
  studentId: number
  note?: MeetingNote
  params: { tarih?: string; tur?: string; konu?: string; baslik?: string }
}) {
  const today = todayIsoDate()
  const [form, setForm] = useState<NoteFormState>(() => initialNoteState(today, note, note ? undefined : noteInitialValuesFrom(params)))
  const [errors, setErrors] = useState<NoteFieldErrors>({})
  const alerts = useQuery({ queryKey: ['alerts', studentId], queryFn: () => alertsApi.forStudent(studentId) })
  // Seçilebilir uyarılar: henüz görüşülmemiş olanlar + (düzenlemede) bu notta zaten işaretlenmiş olanlar
  const linked = new Set(note?.discussedAlertIds ?? [])
  const selectable = (alerts.data?.items ?? []).filter((a) => a.discussedAt === null || linked.has(a.id))

  const mutation = useNoteMutation(
    studentId,
    (request: ReturnType<typeof toNoteRequest>) => (note ? meetingNotesApi.update(note.id, request) : meetingNotesApi.create(studentId, request)),
    () => router.back(),
  )

  const update = <K extends keyof NoteFormState>(key: K, value: NoteFormState[K]) => {
    setForm((current) => ({ ...current, [key]: value }))
    if (key in errors) setErrors((e) => ({ ...e, [key]: undefined }))
  }

  const submit = () => {
    const found = validateMeetingNote(form, today, note?.meetingDate)
    setErrors(found)
    if (Object.keys(found).length === 0) mutation.mutate(toNoteRequest(form))
  }

  return (
    <Screen inTabs>
      <Stack.Screen options={{ title: note ? 'Notu düzenle' : 'Görüşme notu ekle' }} />
      {mutation.isError ? <Alert>{errorText(mutation.error, 'Not kaydedilemedi. Lütfen tekrar deneyin.')}</Alert> : null}
      <Card>
        <DateField
          label="Görüşme tarihi"
          value={form.meetingDate}
          onChange={(value) => update('meetingDate', value)}
          quick={pastQuickDates(today)}
          error={errors.meetingDate}
        />
        <ChipGroup label="Görüşme türü" options={typeOptions} value={form.meetingType} onChange={(value) => update('meetingType', value)} />
        <ChipGroup label="Konu" options={topicOptions} value={form.topic} onChange={(value) => update('topic', value)} />
        {form.topic === 'Other' ? (
          <TextField
            label="Konu başlığı"
            placeholder="ör. Çift anadal başvurusu"
            maxLength={TOPIC_TITLE_MAX}
            value={form.topicTitle}
            onChangeText={(text) => update('topicTitle', text)}
            error={errors.topicTitle}
          />
        ) : null}
        <TextArea
          label="Görüşme özeti"
          maxLength={SUMMARY_MAX}
          value={form.summary}
          onChangeText={(text) => update('summary', text)}
          error={errors.summary}
        />
        <TextArea label="Alınan karar (isteğe bağlı)" maxLength={DECISION_MAX} value={form.decision} onChangeText={(text) => update('decision', text)} />
        <TextArea label="Sonraki adım (isteğe bağlı)" maxLength={NEXT_STEP_MAX} value={form.nextStep} onChangeText={(text) => update('nextStep', text)} />
      </Card>

      {selectable.length > 0 && alerts.data ? (
        <Card title="Bu görüşmede konuşulan uyarılar">
          {selectable.map((alert) => {
            const { title, detail } = describeAlert(alert, alerts.data.gpaThreshold)
            return (
              <Checkbox
                key={alert.id}
                label={`${title} — ${detail}`}
                checked={form.discussedAlertIds.includes(alert.id)}
                onChange={(checked) =>
                  update(
                    'discussedAlertIds',
                    checked ? [...form.discussedAlertIds, alert.id] : form.discussedAlertIds.filter((alertId) => alertId !== alert.id),
                  )
                }
              />
            )
          })}
          <AppText style={styles.muted}>İşaretlenen uyarılar "görüşüldü" olarak bu nota bağlanır.</AppText>
        </Card>
      ) : null}

      <Card>
        <Checkbox
          label="Öğrenciyle paylaş"
          checked={form.isSharedWithStudent}
          onChange={(checked) => update('isSharedWithStudent', checked)}
          help="Paylaşılırsa öğrenci tarih, tür, konu, özet, karar ve sonraki adımı görür. Takip bilgisi öğrenciye gösterilmez."
        />
        <Checkbox label="Takip gerekiyor" checked={form.requiresFollowUp} onChange={(checked) => update('requiresFollowUp', checked)} />
        {form.requiresFollowUp ? (
          <View style={styles.followUp}>
            <TextArea
              label="Takip nedeni"
              placeholder="Öğrenciyi neden takibe aldığınızı kısaca yazın"
              maxLength={FOLLOW_UP_REASON_MAX}
              value={form.followUpReason}
              onChangeText={(text) => update('followUpReason', text)}
              error={errors.followUpReason}
            />
            <AppText style={styles.muted}>Takip nedeni öğrenciye gösterilmez.</AppText>
            <DateField
              label="Sonraki görüşme tarihi (isteğe bağlı)"
              value={form.nextMeetingDate}
              onChange={(value) => update('nextMeetingDate', value)}
              quick={form.meetingDate ? futureQuickDates(form.meetingDate) : []}
              error={errors.nextMeetingDate}
            />
          </View>
        ) : null}
      </Card>

      <Button title={note ? 'Değişiklikleri kaydet' : 'Notu kaydet'} onPress={submit} loading={mutation.isPending} />
    </Screen>
  )
}

const styles = StyleSheet.create({
  muted: { fontSize: fontSizes.sm, color: colors.textMuted },
  followUp: { gap: spacing.sm, paddingLeft: spacing.xl, borderLeftWidth: 2, borderLeftColor: colors.border },
})
