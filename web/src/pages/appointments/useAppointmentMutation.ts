import { useMutation, useQueryClient } from '@tanstack/react-query'
import { ApiError } from '../../api/client'
import type { Appointment } from '../../api/types'

/**
 * Randevu durumunu değiştiren istek. Başarılı olunca randevu listeleri, dilimler ve danışman paneli yenilenir
 * (bir talebin onayı hem listeyi hem dilimin doluluğunu hem de paneldeki sayıları değiştirir).
 */
export function useAppointmentMutation<TVariables>(
  mutationFn: (variables: TVariables) => Promise<Appointment>,
  onSuccess?: (appointment: Appointment) => void,
) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn,
    onSuccess: async (appointment) => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['appointments'] }),
        queryClient.invalidateQueries({ queryKey: ['appointment-slots'] }),
        queryClient.invalidateQueries({ queryKey: ['advisor-dashboard'] }),
        // Öğrenci ana sayfası (yaklaşan randevu, yanıt bekleyen öneriler)
        queryClient.invalidateQueries({ queryKey: ['student-dashboard'] }),
        // Menü rozetleri (bekleyen talepler) ve bildirimler
        queryClient.invalidateQueries({ queryKey: ['notifications'] }),
      ])
      onSuccess?.(appointment)
    },
  })
}

/** Sunucunun Türkçe hata mesajı; yoksa verilen genel mesaj. */
export function errorText(error: unknown, fallback: string): string {
  return error instanceof ApiError ? error.message : fallback
}
