// Web'deki web/src/lib/studentHome.ts dosyasının kopyası (mobilde kullanılan kısım). Biri değişirse diğeri de güncellenir.
import type { StudentDashboard } from '../api/types'
import { formatDayLong, formatTime } from './appointments'

/**
 * Başlık altındaki özet cümle: öğrencinin yapması gerekenler önce (saat önerisi, belge düzeltmesi), sonra sıradaki randevu.
 * Hiçbiri yoksa "Bekleyen bir işiniz yok". Risk ya da uyarı ifadesi içermez (K-34).
 */
export function homeSummary(
  dashboard: Pick<StudentDashboard, 'proposedCount' | 'documentCorrectionCount' | 'nextAppointment'>,
): string {
  const parts: string[] = []
  if (dashboard.proposedCount > 0) {
    parts.push(`Yanıt bekleyen ${dashboard.proposedCount} saat öneriniz var`)
  }
  if (dashboard.documentCorrectionCount > 0) {
    parts.push(`${dashboard.documentCorrectionCount} belgeniz için düzeltme istendi`)
  }
  if (dashboard.nextAppointment) {
    const next = dashboard.nextAppointment
    parts.push(`Sıradaki randevunuz ${formatDayLong(next.date)}, ${formatTime(next.startTime)}`)
  }
  return parts.length > 0 ? parts.join(' · ') : 'Bekleyen bir işiniz yok'
}
