import { useMutation, useQueryClient } from '@tanstack/react-query'
import { ApiError, NetworkError } from '../api/client'
import type { Appointment } from '../api/types'

/**
 * Randevu durumunu değiştiren istek (web'deki useAppointmentMutation). Başarılı olunca randevu listeleri, dilimler,
 * öğrenci ana sayfası ve bildirimler yenilenir: bir talebin kabulü hepsini değiştirir.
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
        queryClient.invalidateQueries({ queryKey: ['student-dashboard'] }),
        queryClient.invalidateQueries({ queryKey: ['notifications'] }),
      ])
      onSuccess?.(appointment)
    },
  })
}

/** Belge listesini değiştiren istek (web'deki useDocumentMutation): belgeler, ana sayfadaki sayılar ve bildirimler yenilenir. */
export function useDocumentMutation<TVariables, TResult>(mutationFn: (variables: TVariables) => Promise<TResult>, onSuccess?: () => void) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn,
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['documents'] }),
        queryClient.invalidateQueries({ queryKey: ['student-dashboard'] }),
        queryClient.invalidateQueries({ queryKey: ['notifications'] }),
      ])
      onSuccess?.()
    },
  })
}

/** Sunucunun Türkçe hata mesajı veya bağlantı hatası metni; ikisi de değilse verilen genel mesaj. */
export function errorText(error: unknown, fallback: string): string {
  return error instanceof ApiError || error instanceof NetworkError ? error.message : fallback
}
