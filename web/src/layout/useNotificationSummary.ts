import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect } from 'react'
import { notificationsApi } from '../api/notifications'

/** Okunmamış sayısı ve menü rozetleri 60 saniyede bir ve sekme odaklanınca yenilenir (periyodik sorgu kararı). */
export const SUMMARY_REFETCH_MS = 60_000

export function useNotificationSummary() {
  return useQuery({
    queryKey: ['notifications', 'summary'],
    queryFn: notificationsApi.summary,
    refetchInterval: SUMMARY_REFETCH_MS,
    refetchOnWindowFocus: true,
  })
}

/**
 * Bildirim listesi her yeni veri aldığında (açılış, sayfa değişimi, yenileme) özeti de yeniler; yoksa liste yeni
 * bildirimi gösterirken rozet 60 saniyelik döngüye kadar eski sayıda kalır. dataUpdatedAt 0 ise liste henüz gelmemiştir.
 */
export function useSyncSummaryWithList(dataUpdatedAt: number) {
  const queryClient = useQueryClient()
  useEffect(() => {
    if (dataUpdatedAt > 0) void queryClient.invalidateQueries({ queryKey: ['notifications', 'summary'], exact: true })
  }, [dataUpdatedAt, queryClient])
}
