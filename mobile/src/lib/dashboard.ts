// Web'deki web/src/lib/dashboard.ts dosyasının kopyası. Biri değişirse diğeri de güncellenir.
import type { AdvisorDashboard, AlertType, DashboardAlertGroup, DashboardStudent } from '../api/types'
import { formatGpa, todayIsoDate } from './format'

/** Uyarı grubunun rozet metni (değerler sunucudan o anki OBİS verisiyle gelir). */
export function alertBadgeLabel(group: DashboardAlertGroup): string {
  switch (group.type) {
    case 'LowGpa':
      return `GANO ${formatGpa(group.gpa)}`
    case 'AbsenceNearLimit':
      return `${group.count} derste devamsızlık`
    case 'CourseRepeat':
      return group.count > 1 ? `${group.count} derste tekrar` : `Ders tekrarı (${group.maxAttempt ?? '?'}.)`
    case 'MissingMandatoryCourses':
      return group.missingCount === null ? 'Zorunlu ders eksik' : `${group.missingCount} zorunlu ders eksik`
  }
}

export interface StudentBadge {
  label: string
  /** Görüşülmemiş uyarı turuncu; görüşülmüş uyarı ve yalnızca takip nötr. */
  tone: 'warning' | 'neutral' | 'info'
  /** Ana rozet dışındaki uyarı/takip sayısı ("+2"). */
  extraCount: number
  /** Ekran okuyucu ve ipucu için tüm nedenlerin metni. */
  fullText: string
}

/**
 * Satırın ana rozeti. Sunucu uyarıları öncelik sırasıyla verir (görüşülmemiş önce, sonra GANO > devamsızlık > tekrar > eksik ders);
 * ilki ana rozettir. Uyarı yoksa öğrenci yalnızca takip işareti nedeniyle listededir.
 */
export function studentBadge(student: DashboardStudent): StudentBadge {
  const reasons = student.alerts.map((g) => alertBadgeLabel(g) + (g.undiscussedCount === 0 ? ' (görüşüldü)' : ''))
  if (student.requiresFollowUp) reasons.push('Takip işareti')

  const primary = student.alerts[0]
  if (!primary) {
    return { label: 'Takip', tone: 'info', extraCount: 0, fullText: reasons.join(', ') }
  }
  const discussed = primary.undiscussedCount === 0
  return {
    label: alertBadgeLabel(primary) + (discussed ? ' · görüşüldü' : ''),
    tone: discussed ? 'neutral' : 'warning',
    extraCount: reasons.length - 1,
    fullText: reasons.join(', '),
  }
}

const alertTypeWords: Record<AlertType, string> = {
  LowGpa: 'GANO',
  AbsenceNearLimit: 'devamsızlık',
  CourseRepeat: 'ders tekrarı',
  MissingMandatoryCourses: 'eksik ders',
}

/** KPI alt satırı: "GANO, devamsızlık, ders tekrarı". Yalnızca takip varsa "Takip işaretli görüşmeler". */
export function attentionReasons(dashboard: AdvisorDashboard): string {
  if (dashboard.attentionCount === 0) return 'Şu an uyarı yok'
  if (dashboard.attentionAlertTypes.length === 0) return 'Takip işaretli görüşmeler'
  const words = dashboard.attentionAlertTypes.map((t) => alertTypeWords[t])
  return words.join(', ').replace(/^./, (c) => c.toLocaleUpperCase('tr-TR'))
}

/** "1–4. sınıf", "3. sınıf"; öğrenci yoksa boş. */
export function classYearRange(min: number | null, max: number | null): string {
  if (min === null || max === null) return ''
  return min === max ? `${min}. sınıf` : `${min}–${max}. sınıf`
}

/** Randevu cümlesi: "Önümüzdeki 7 günde 3 randevunuz ve 2 bekleyen talebiniz var"; ikisi de yoksa boş. */
export function appointmentSummary(dashboard: Pick<AdvisorDashboard, 'nextSevenDaysCount' | 'pendingRequestCount'>): string {
  const { nextSevenDaysCount: upcoming, pendingRequestCount: pending } = dashboard
  if (upcoming > 0 && pending > 0) return `Önümüzdeki 7 günde ${upcoming} randevunuz ve ${pending} bekleyen talebiniz var`
  if (upcoming > 0) return `Önümüzdeki 7 günde ${upcoming} randevunuz var`
  if (pending > 0) return `${pending} bekleyen randevu talebiniz var`
  return ''
}

/** "Bekleyen randevu talebi" KPI notu: en eski talebin kaç gün önce geldiği (danışmanın yerel gününe göre). */
export function oldestPendingNote(oldestCreatedAt: string | null, today: string): string {
  if (!oldestCreatedAt) return 'Bekleyen talep yok'
  const days = Math.round((Date.parse(`${today}T00:00:00Z`) - Date.parse(`${todayIsoDate(new Date(oldestCreatedAt))}T00:00:00Z`)) / 86_400_000)
  if (days <= 0) return 'En eskisi bugün'
  if (days === 1) return 'En eskisi dün'
  return `En eskisi ${days} gün önce`
}

/** Başlık altındaki özet: "Önümüzdeki 7 günde 3 randevunuz var · 7 öğrenci dikkat gerektiriyor · 1 takip görüşmesi gecikti". */
export function dashboardSummary(dashboard: AdvisorDashboard): string {
  const parts = [
    appointmentSummary(dashboard),
    dashboard.attentionCount === 0
      ? 'Dikkat gerektiren öğrenci yok'
      : `${dashboard.attentionCount} öğrenci dikkat gerektiriyor`,
  ]
  if (dashboard.overdueFollowUpCount > 0) {
    parts.push(`${dashboard.overdueFollowUpCount} takip görüşmesi gecikti`)
  }
  return parts.filter(Boolean).join(' · ')
}
