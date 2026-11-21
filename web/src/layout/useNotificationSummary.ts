import { useQuery } from '@tanstack/react-query'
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
