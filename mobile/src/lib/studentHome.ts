// Web'deki web/src/lib/studentHome.ts dosyasının kopyası (mobilde kullanılan kısım). Biri değişirse diğeri de güncellenir.
import type { StudentAcademicSummary, StudentDashboard } from '../api/types'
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

/**
 * "Zorunlu dersler" kutusunun alt notu. Gelecek yarıyılların dersleri doğal olarak eksiktir; yalnızca planlandığı
 * yarıyılı geride kalmış olanların sayısı yazılır (nötr metin, K-41).
 */
export function mandatoryNote(academic: Pick<StudentAcademicSummary, 'hasCurriculum' | 'overdueMandatoryCount'>): string {
  if (!academic.hasCurriculum) return 'Bölüm müfredatı henüz girilmedi'
  if (academic.overdueMandatoryCount === 0) return 'Planlanan yarıyılı geçmiş ders yok'
  return `${academic.overdueMandatoryCount} dersin planlandığı yarıyıl geride kaldı`
}

/** Devamsızlık hücresi: "3 / 4"; OBİS'te devamsızlık tutulmayan derste "—". */
export function absenceText(course: { absenceCount: number | null; absenceLimit: number | null }): string {
  return course.absenceCount === null || course.absenceLimit === null ? '—' : `${course.absenceCount} / ${course.absenceLimit}`
}
