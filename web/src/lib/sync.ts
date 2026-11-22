import type { SyncRunItem, SyncTrigger } from '../api/types'

/** Çalışma devam ederken durumun yeniden sorulma aralığı. */
export const SYNC_POLL_MS = 3000

export const syncTriggerLabels: Record<SyncTrigger, string> = {
  Scheduled: 'Gece görevi',
  Manual: 'Elle',
  Startup: 'Uygulama açılışı',
}

/** Veri kaynağı adı → ekranda gösterilen ad. */
export function syncSourceLabel(source: string): string {
  return source === 'Fake' ? 'Sahte veri' : source
}

/** "2 dk 5 sn", "12 sn"; bir saniyeden kısa çalışmalar "1 sn'den kısa". */
export function syncDuration(run: Pick<SyncRunItem, 'startedAt' | 'finishedAt'>): string {
  const seconds = Math.round((new Date(run.finishedAt).getTime() - new Date(run.startedAt).getTime()) / 1000)
  if (seconds < 1) return "1 sn'den kısa"
  const minutes = Math.floor(seconds / 60)
  return minutes > 0 ? `${minutes} dk ${seconds % 60} sn` : `${seconds} sn`
}
