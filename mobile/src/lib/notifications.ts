// Web'deki web/src/lib/notifications.ts dosyasının kopyası (mobilde kullanılan kısım). Biri değişirse diğeri de güncellenir.
import { formatLocalDate } from './format'

/** Okunmamış sayısının rozette gösterimi: 10 ve üstü "9+". */
export function badgeCount(count: number): string {
  return count > 9 ? '9+' : String(count)
}

/** Bildirim zamanı: "az önce", "15 dk önce", "3 saat önce", "dün", sonra "14 Eki 2026". */
export function formatNotificationTime(isoDateTime: string, now: Date = new Date()): string {
  const time = new Date(isoDateTime)
  const minutes = Math.floor((now.getTime() - time.getTime()) / 60_000)
  if (minutes < 1) return 'az önce'
  if (minutes < 60) return `${minutes} dk önce`
  const startOfToday = new Date(now.getFullYear(), now.getMonth(), now.getDate()).getTime()
  if (time.getTime() >= startOfToday) return `${Math.floor(minutes / 60)} saat önce`
  if (time.getTime() >= startOfToday - 86_400_000) return 'dün'
  return formatLocalDate(isoDateTime)
}
