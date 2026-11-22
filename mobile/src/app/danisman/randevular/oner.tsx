import { useQuery } from '@tanstack/react-query'
import { router, useLocalSearchParams } from 'expo-router'
import { useState } from 'react'
import { StyleSheet, View } from 'react-native'
import { appointmentsApi } from '../../../api/appointments'
import { Card, TextArea } from '../../../components/kit'
import { Alert, AppText, Button, Loading, Screen } from '../../../components/ui'
import { WeekSlotPicker, type SelectedSlot } from '../../../components/WeekSlotPicker'
import { errorText, useAppointmentMutation } from '../../../hooks/mutations'
import { formatAppointmentDateTime, formatSlotLong } from '../../../lib/appointments'
import { colors, fontSizes, radii, spacing } from '../../../theme'

const NOTE_MAX = 500

/**
 * "Başka saat öner" (rapor Senaryo 3 adım 4; web'deki ProposeDialog): danışman kendi müsait dilimlerinden birini
 * seçer; öğrenci kabul edince randevu onaylanır. Dilimlerin doluluğunu sunucu hesaplar. Müsait saatler web'den eklenir.
 */
export default function ProposeTime() {
  const params = useLocalSearchParams<{ id: string; ogrenci?: string; tarih?: string; saat?: string }>()
  const id = Number(params.id)
  const [week, setWeek] = useState<string | undefined>(params.tarih)
  const [selected, setSelected] = useState<SelectedSlot | null>(null)
  const [note, setNote] = useState('')
  const [error, setError] = useState<string>()
  const slots = useQuery({ queryKey: ['appointment-slots', week], queryFn: () => appointmentsApi.slots(week) })
  const mutation = useAppointmentMutation(
    (slot: SelectedSlot) => appointmentsApi.propose(id, { date: slot.date, startTime: slot.startTime, note: note.trim() || null }),
    () => router.back(),
  )

  const submit = () => {
    if (!selected) {
      setError('Önermek için bir saat seçin.')
      return
    }
    mutation.mutate(selected)
  }

  return (
    <Screen inTabs>
      <AppText style={styles.secondary}>
        {params.ogrenci ?? 'Öğrenci'}
        {params.tarih && params.saat ? ` · ${formatAppointmentDateTime(params.tarih, params.saat)}` : ''} için talep. Öğrenci önerdiğiniz
        saati kabul edince randevu onaylanır.
      </AppText>
      {mutation.isError ? <Alert>{errorText(mutation.error, 'Saat önerilemedi. Lütfen tekrar deneyin.')}</Alert> : null}
      <Card title="Saat seçin">
        {slots.isError ? <Alert>{errorText(slots.error, 'Müsait saatler yüklenemedi.')}</Alert> : null}
        {slots.isPending ? <Loading label="Müsait saatler yükleniyor" /> : null}
        {slots.data && slots.data.slots.length === 0 && slots.data.weekStart === slots.data.firstWeekStart ? (
          <Alert variant="info">Tanımlı müsait saatiniz yok. Haftalık müsait saatlerinizi web uygulamasından ekleyin.</Alert>
        ) : slots.data ? (
          <WeekSlotPicker
            data={slots.data}
            selected={selected}
            busy={slots.isFetching}
            onSelect={(slot) => {
              setSelected(slot)
              setError(undefined)
            }}
            onWeekChange={(next) => {
              setSelected(null)
              setWeek(next)
            }}
          />
        ) : null}
      </Card>
      <Card>
        <View style={styles.selectedBox} accessibilityLiveRegion="polite">
          <AppText style={styles.muted}>Önerilen saat</AppText>
          <AppText weight="semibold" style={styles.selectedValue}>
            {selected ? formatSlotLong(selected.date, selected.startTime, selected.endTime) : 'Henüz saat seçilmedi'}
          </AppText>
        </View>
        {error ? (
          <AppText style={styles.error} accessibilityRole="alert">
            {error}
          </AppText>
        ) : null}
        <TextArea label="Öğrenciye not (isteğe bağlı)" maxLength={NOTE_MAX} value={note} onChangeText={setNote} />
        <Button title="Saati öner" onPress={submit} loading={mutation.isPending} />
      </Card>
    </Screen>
  )
}

const styles = StyleSheet.create({
  secondary: { fontSize: fontSizes.md, color: colors.textSecondary },
  muted: { fontSize: fontSizes.sm, color: colors.textMuted },
  selectedBox: { backgroundColor: colors.primarySoft, borderRadius: radii.md, padding: spacing.md, gap: 2 },
  selectedValue: { fontSize: fontSizes.lg, color: colors.primary },
  error: { color: colors.warning, fontSize: fontSizes.sm },
})
