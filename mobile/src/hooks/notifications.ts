import { focusManager, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect } from 'react'
import { AppState, Platform } from 'react-native'
import { notificationsApi } from '../api/notifications'

/** Okunmamış bildirim sayısının yenilenme aralığı (web'le aynı). */
export const SUMMARY_REFETCH_MS = 60_000

/**
 * Bildirim özeti (sekme rozeti). Uygulama ön plandayken 60 sn'de bir sorgulanır; arka planda sorgu yapılmaz
 * (react-query yalnızca "odakta" iken periyodik sorgu yapar), ön plana dönünce hemen yenilenir.
 */
export function useNotificationSummary(enabled = true) {
  return useQuery({
    queryKey: ['notifications', 'summary'],
    queryFn: notificationsApi.summary,
    refetchInterval: SUMMARY_REFETCH_MS,
    refetchOnWindowFocus: true,
    enabled,
  })
}

/**
 * Bildirim listesi her yeni veri aldığında (açılış, odağa dönüş, çekip yenileme) özeti de yeniler; yoksa liste yeni
 * bildirimi gösterirken sekme rozeti 60 saniyelik döngüye kadar eski sayıda kalır. Web'deki aynı adlı hook'un karşılığı.
 */
export function useSyncSummaryWithList(dataUpdatedAt: number) {
  const queryClient = useQueryClient()
  useEffect(() => {
    if (dataUpdatedAt > 0) void queryClient.invalidateQueries({ queryKey: ['notifications', 'summary'], exact: true })
  }, [dataUpdatedAt, queryClient])
}

/** React Native'de "pencere odağı" uygulamanın ön planda olmasıdır; react-query'ye AppState üzerinden bildirilir. */
export function useAppFocusManager() {
  useEffect(() => {
    if (Platform.OS === 'web') return
    const subscription = AppState.addEventListener('change', (state) => focusManager.setFocused(state === 'active'))
    return () => subscription.remove()
  }, [])
}
