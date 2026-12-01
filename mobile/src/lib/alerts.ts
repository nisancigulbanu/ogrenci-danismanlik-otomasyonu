// Web'deki web/src/lib/alerts.ts dosyasının kopyası. Biri değişirse diğeri de güncellenir.
import type { StudentAlert } from '../api/types'
import { formatGpa } from './format'

/** Uyarının başlığı ve ayrıntı satırı (değerler sunucudan o anki OBİS verisiyle gelir). */
export function describeAlert(alert: StudentAlert, gpaThreshold: number): { title: string; detail: string } {
  switch (alert.type) {
    case 'LowGpa':
      return { title: `GANO ${formatGpa(gpaThreshold)} altına düştü`, detail: `GANO ${formatGpa(alert.gpa)}` }
  }
}
