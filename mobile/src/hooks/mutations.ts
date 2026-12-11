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
        queryClient.invalidateQueries({ queryKey: ['advisor-dashboard'] }),
        queryClient.invalidateQueries({ queryKey: ['notifications'] }),
      ])
      onSuccess?.(appointment)
    },
  })
}

/** Belge listesini değiştiren istek (web'deki useDocumentMutation): belgeler, ana sayfa ve paneldeki sayılar, bildirimler yenilenir. */
export function useDocumentMutation<TVariables, TResult>(mutationFn: (variables: TVariables) => Promise<TResult>, onSuccess?: () => void) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn,
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['documents'] }),
        // Kategorilerdeki "kim yükledi" ve öğrencinin istenen belgeleri (8.6)
        queryClient.invalidateQueries({ queryKey: ['document-categories'] }),
        queryClient.invalidateQueries({ queryKey: ['student-dashboard'] }),
        queryClient.invalidateQueries({ queryKey: ['advisor-dashboard'] }),
        queryClient.invalidateQueries({ queryKey: ['notifications'] }),
      ])
      onSuccess?.()
    },
  })
}

/**
 * Görüşme notunu değiştiren istek (ekle, düzenle, sil): öğrencinin not listesi, öğrenci listesindeki "son görüşme",
 * uyarıların "görüşüldü" durumu ve paneldeki takip sayıları yenilenir.
 */
export function useNoteMutation<TVariables, TResult>(
  studentId: number,
  mutationFn: (variables: TVariables) => Promise<TResult>,
  onSuccess?: () => void,
) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn,
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['meeting-notes', studentId] }),
        queryClient.invalidateQueries({ queryKey: ['students'] }),
        queryClient.invalidateQueries({ queryKey: ['alerts', studentId] }),
        queryClient.invalidateQueries({ queryKey: ['advisor-dashboard'] }),
      ])
      onSuccess?.()
    },
  })
}

/** Sunucunun Türkçe hata mesajı veya bağlantı hatası metni; ikisi de değilse verilen genel mesaj. */
export function errorText(error: unknown, fallback: string): string {
  return error instanceof ApiError || error instanceof NetworkError ? error.message : fallback
}

/** Belge kategorisini değiştiren istek (8.6): kategoriler ve belge listeleri yenilenir. */
export function useCategoryMutation<TVariables, TResult>(mutationFn: (variables: TVariables) => Promise<TResult>, onSuccess?: () => void) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn,
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['document-categories'] }),
        queryClient.invalidateQueries({ queryKey: ['documents'] }),
      ])
      onSuccess?.()
    },
  })
}
