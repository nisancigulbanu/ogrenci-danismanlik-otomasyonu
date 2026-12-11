import { useQuery, useQueryClient } from '@tanstack/react-query'
import { Stack, useLocalSearchParams } from 'expo-router'
import { useCallback } from 'react'
import { studentsApi } from '../../../../api/students'
import {
  AlertsSection,
  InfoFormSection,
  NotesSection,
  ObsSection,
  StudentAppointmentsSection,
  StudentDocumentsSection,
} from '../../../../components/advisor/StudentSections'
import { ScholarshipScoreSection } from '../../../../components/advisor/ScholarshipScoreSection'
import { EmailsSection } from '../../../../components/advisor/EmailsSection'
import { Alert, Button, Loading, Screen } from '../../../../components/ui'
import { errorText } from '../../../../hooks/mutations'
import { useRefreshOnFocus } from '../../../../hooks/useRefreshOnFocus'

/**
 * Öğrenci detay (tasarım 6, rapor Senaryo 2; web'deki StudentDetailPage). Üstte OBS'den gelen salt okunur bilgiler
 * (gri panel), altta danışmanlık kayıtları, uyarılar, randevular ve belgeler. Sunucu yalnızca danışmanın aktif
 * öğrencisi için yanıt verir; görüntüleme sunucuda audit'e yazılır.
 */
export default function StudentDetailScreen() {
  const { id: rawId } = useLocalSearchParams<{ id: string }>()
  const id = Number(rawId)
  const valid = Number.isInteger(id) && id > 0
  const queryClient = useQueryClient()
  const query = useQuery({ queryKey: ['student', id], queryFn: () => studentsApi.detail(id), enabled: valid })

  // Ekran odağa gelince ve aşağı çekince tüm bölümler yenilenir (not formundan dönüş, başka sekmede yapılan işlem)
  const refreshAll = useCallback(
    () =>
      Promise.all(
        [['student', id], ['curriculum-progress', id], ['alerts', id], ['meeting-notes', id], ['appointments', 'student', id], ['documents', 'student', id], ['info-form', id], ['scholarship-score', id], ['emails', 'student', id]].map(
          (queryKey) => queryClient.invalidateQueries({ queryKey }),
        ),
      ),
    [queryClient, id],
  )
  useRefreshOnFocus(refreshAll)

  const title = query.data ? `${query.data.firstName} ${query.data.lastName}` : 'Öğrenci'

  if (!valid) {
    return (
      <Screen inTabs>
        <Alert>Öğrenci bulunamadı.</Alert>
      </Screen>
    )
  }
  if (query.isPending) return <Loading label="Öğrenci bilgileri yükleniyor" />
  if (query.isError) {
    return (
      <Screen inTabs>
        <Stack.Screen options={{ title }} />
        <Alert>{errorText(query.error, 'Öğrenci bilgileri yüklenemedi.')}</Alert>
        <Button title="Tekrar dene" variant="secondary" onPress={() => void query.refetch()} />
      </Screen>
    )
  }
  return (
    <Screen inTabs refreshing={query.isRefetching} onRefresh={() => void refreshAll()}>
      <Stack.Screen options={{ title }} />
      <ObsSection student={query.data} />
      <NotesSection studentId={id} />
      <AlertsSection studentId={id} />
      <StudentAppointmentsSection studentId={id} />
      <StudentDocumentsSection studentId={id} />
      <EmailsSection studentId={id} />
      <ScholarshipScoreSection studentId={id} />
      <InfoFormSection studentId={id} />
    </Screen>
  )
}
