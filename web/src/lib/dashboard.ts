import type { AdvisorDashboard, AlertType, DashboardAlertGroup, DashboardStudent } from '../api/types'
import { formatGpa } from './format'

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

/** Başlık altındaki özet: "7 öğrenci dikkat gerektiriyor · 1 takip görüşmesi gecikti". */
export function dashboardSummary(dashboard: AdvisorDashboard): string {
  const parts = [
    dashboard.attentionCount === 0
      ? 'Dikkat gerektiren öğrenci yok'
      : `${dashboard.attentionCount} öğrenci dikkat gerektiriyor`,
  ]
  if (dashboard.overdueFollowUpCount > 0) {
    parts.push(`${dashboard.overdueFollowUpCount} takip görüşmesi gecikti`)
  }
  return parts.join(' · ')
}
