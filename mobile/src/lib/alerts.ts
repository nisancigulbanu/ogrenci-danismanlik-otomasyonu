// Web'deki web/src/lib/alerts.ts dosyasının kopyası. Biri değişirse diğeri de güncellenir.
import type { StudentAlert } from '../api/types'
import { formatGpa } from './format'

/** Uyarının başlığı ve ayrıntı satırı (değerler sunucudan o anki OBİS verisiyle gelir). */
export function describeAlert(alert: StudentAlert, gpaThreshold: number): { title: string; detail: string } {
  switch (alert.type) {
    case 'LowGpa':
      return { title: `GANO ${formatGpa(gpaThreshold)} altına düştü`, detail: `GANO ${formatGpa(alert.gpa)}` }
    case 'AbsenceNearLimit': {
      const exceeded = alert.absenceCount !== null && alert.absenceLimit !== null && alert.absenceCount > alert.absenceLimit
      return {
        title: exceeded ? 'Devamsızlık sınırı aşıldı' : 'Devamsızlık sınırına yakın',
        detail: `${alert.courseName ?? alert.courseCode ?? 'Ders'}: ${alert.absenceCount ?? '—'} / ${alert.absenceLimit ?? '—'} hafta`,
      }
    }
    case 'MissingMandatoryCourses': {
      const codes = alert.missingCourseCodes ?? []
      return {
        title: `Geride kalan zorunlu ders (${codes.length})`,
        detail: `${codes.join(', ')} · bu dönem açık ama alınmıyor`,
      }
    }
    case 'CourseRepeat':
      return {
        title: `Ders tekrarı (${alert.attemptNumber ?? '?'}. alış)`,
        detail: `${alert.courseCode ?? ''} ${alert.courseName ?? ''}`.trim(),
      }
  }
}
