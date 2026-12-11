import { useQuery } from '@tanstack/react-query'
import { router } from 'expo-router'
import { useState } from 'react'
import { StyleSheet, View } from 'react-native'
import { appointmentsApi } from '../../../api/appointments'
import type { AppointmentSlots, MeetingTopic, MeetingType } from '../../../api/types'
import { paths } from '../../../auth/paths'
import { AdvisorCard, Card, ChipGroup, TextArea } from '../../../components/kit'
import { Alert, AppText, Button, Loading, Screen, TextField } from '../../../components/ui'
import { WeekSlotPicker, type SelectedSlot } from '../../../components/WeekSlotPicker'
import { errorText, useAppointmentMutation } from '../../../hooks/mutations'
import { appointmentMeetingTypes, formatSlotLong } from '../../../lib/appointments'
import { meetingTopicLabels, meetingTypeLabels } from '../../../lib/format'
import { colors, fontSizes, radii, spacing } from '../../../theme'

const DESCRIPTION_MAX = 500
/** Sunucudaki AppointmentRules.TopicTitleMaxLength ile aynı. */
const TOPIC_TITLE_MAX = 100
const typeOptions = appointmentMeetingTypes.map((t) => ({ value: t, label: meetingTypeLabels[t] }))
const topicOptions = (Object.keys(meetingTopicLabels) as MeetingTopic[]).map((t) => ({ value: t, label: meetingTopicLabels[t] }))

/**
 * Randevu talebi (tasarım 13, rapor Senaryo 3). Danışman ve dilimler sunucudan gelir: öğrenci yalnızca aktif
 * danışmanından, onun müsait saatlerinden talep eder. Açık talep sınırı sunucunun canRequest bayrağıyla gösterilir.
 */
export default function NewAppointment() {
  const [week, setWeek] = useState<string>()
  const slots = useQuery({ queryKey: ['appointment-slots', week], queryFn: () => appointmentsApi.slots(week) })

  if (slots.isPending) return <Loading label="Randevu saatleri yükleniyor" />
  if (slots.isError) {
    return (
      <Screen inTabs>
        <Alert>{errorText(slots.error, 'Randevu saatleri yüklenemedi.')}</Alert>
        <Button title="Tekrar dene" variant="secondary" onPress={() => void slots.refetch()} />
      </Screen>
    )
  }
  if (slots.data.advisor === null) {
    return (
      <Screen inTabs>
        <Alert variant="info">Henüz atanmış bir danışmanınız yok. Danışmanınız atandığında buradan randevu talep edebilirsiniz.</Alert>
      </Screen>
    )
  }
  return (
    <Screen inTabs>
      <AdvisorCard advisor={slots.data.advisor} />
      <RequestForm slots={slots.data} busy={slots.isFetching} onWeekChange={setWeek} />
    </Screen>
  )
}

function RequestForm({ slots, busy, onWeekChange }: { slots: AppointmentSlots; busy: boolean; onWeekChange: (week: string) => void }) {
  const [selected, setSelected] = useState<SelectedSlot | null>(null)
  const [meetingType, setMeetingType] = useState<MeetingType>('InPerson')
  const [topic, setTopic] = useState<MeetingTopic>('AcademicStatus')
  const [topicTitle, setTopicTitle] = useState('')
  const [topicTitleError, setTopicTitleError] = useState<string>()
  const [description, setDescription] = useState('')
  const [error, setError] = useState<string>()
  const mutation = useAppointmentMutation(
    (slot: SelectedSlot) =>
      appointmentsApi.create({
        date: slot.date,
        startTime: slot.startTime,
        meetingType,
        topic,
        // Başlık yalnızca "Diğer" konusunda gönderilir (sunucu başka konularda zaten yok sayar)
        topicTitle: topic === 'Other' ? topicTitle.trim() : null,
        description: description.trim() || null,
      }),
    // Listeye dönülür; liste "talebiniz iletildi" bilgisini gösterir
    () => router.dismissTo({ pathname: paths.studentAppointments, params: { gonderildi: '1' } }),
  )

  const submit = () => {
    // Kural sunucuda da denetlenir; burada yalnızca hızlı geri bildirim için tekrarlanır
    const missingTitle = topic === 'Other' && topicTitle.trim() === ''
    setTopicTitleError(missingTitle ? 'Konu başlığını yazın.' : undefined)
    if (!selected) {
      setError('Önce bir saat seçin.')
      return
    }
    if (missingTitle) return
    mutation.mutate(selected)
  }

  return (
    <>
      <Card title="1. Saat seçin">
        {slots.slots.length === 0 ? (
          <AppText style={styles.muted}>Danışmanınızın bu hafta müsait saati yok. Sonraki haftalara bakabilirsiniz.</AppText>
        ) : null}
        <WeekSlotPicker
          data={slots}
          selected={selected}
          busy={busy}
          onSelect={(slot) => {
            setSelected(slot)
            setError(undefined)
          }}
          onWeekChange={(next) => {
            setSelected(null)
            onWeekChange(next)
          }}
        />
      </Card>

      <Card title="2. Görüşme detayları">
        {!slots.canRequest ? (
          <Alert variant="info">
            Aynı anda en fazla {slots.maxOpenRequests} açık talebiniz olabilir. Yeni talep için mevcut taleplerinizin yanıtlanmasını
            bekleyin veya birini iptal edin.
          </Alert>
        ) : null}
        {mutation.isError ? <Alert>{errorText(mutation.error, 'Talep gönderilemedi. Lütfen tekrar deneyin.')}</Alert> : null}

        <ChipGroup label="Görüşme türü" options={typeOptions} value={meetingType} onChange={setMeetingType} />
        <ChipGroup
          label="Konu"
          options={topicOptions}
          value={topic}
          onChange={(value) => {
            setTopic(value)
            setTopicTitleError(undefined)
          }}
        />
        {topic === 'Other' ? (
          <TextField
            label="Konu başlığı"
            placeholder="Görüşmek istediğiniz konuyu kısaca yazın"
            maxLength={TOPIC_TITLE_MAX}
            value={topicTitle}
            error={topicTitleError}
            onChangeText={(text) => {
              setTopicTitle(text)
              if (text.trim()) setTopicTitleError(undefined)
            }}
          />
        ) : null}
        <TextArea label="Açıklama (isteğe bağlı)" maxLength={DESCRIPTION_MAX} value={description} onChangeText={setDescription} />

        <View style={styles.selectedBox} accessibilityLiveRegion="polite">
          <AppText style={styles.muted}>Seçilen saat</AppText>
          <AppText weight="semibold" style={styles.selectedValue}>
            {selected ? formatSlotLong(selected.date, selected.startTime, selected.endTime) : 'Henüz saat seçilmedi'}
          </AppText>
        </View>
        {error ? (
          <AppText style={styles.error} accessibilityRole="alert">
            {error}
          </AppText>
        ) : null}

        <Button title="Talebi gönder" onPress={submit} loading={mutation.isPending} disabled={!slots.canRequest} />
      </Card>
    </>
  )
}

const styles = StyleSheet.create({
  muted: { fontSize: fontSizes.sm, color: colors.textMuted },
  selectedBox: { backgroundColor: colors.primarySoft, borderRadius: radii.md, padding: spacing.md, gap: 2 },
  selectedValue: { fontSize: fontSizes.lg, color: colors.primary },
  error: { color: colors.warning, fontSize: fontSizes.sm },
})
