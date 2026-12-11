import type { InfoFormStatus, MissingField } from '../../api/types'
import { Badge } from '../../components/Badge'
import { infoFormStatusLabels, infoFormSteps } from '../../lib/infoForm'
import styles from './InfoForm.module.css'

/**
 * Formun durumu (8.2): "Gönderildi" (yeşil), "Taslak · %70" (turuncu), "Açılmadı" (gri). Renk tek başına anlam
 * taşımaz; rozetin metni durumu söyler. Öğrenci listesi, öğrenci detayı ve öğrencinin kendi formu aynı rozeti kullanır.
 */
export function FormStatusBadge({ status, percent }: { status: InfoFormStatus; percent?: number | null }) {
  if (status === 'Submitted') return <Badge tone="success">{infoFormStatusLabels.Submitted}</Badge>
  if (status === 'Draft') {
    return <Badge tone="warning">{percent === null || percent === undefined ? 'Taslak' : `Taslak · %${percent}`}</Badge>
  }
  return <Badge tone="neutral">{infoFormStatusLabels.NotStarted}</Badge>
}

/** Doluluk çubuğu: zorunlu alanların yüzde kaçı dolu (sunucu hesaplar). */
export function FormProgressBar({ percent, label = 'Form doluluğu' }: { percent: number; label?: string }) {
  return (
    <div className={styles.progressRow}>
      <div
        className={styles.progress}
        role="progressbar"
        aria-label={label}
        aria-valuemin={0}
        aria-valuemax={100}
        aria-valuenow={percent}
      >
        <div className={`${styles.progressBar} ${percent === 100 ? styles.progressDone : ''}`} style={{ width: `${percent}%` }} />
      </div>
      <span className={styles.progressText}>%{percent} dolu</span>
    </div>
  )
}

/** Eksik zorunlu alanlar, adımlarına göre; her adımın yanında "adıma git" bağlantısı. */
export function MissingList({ missing, onGo }: { missing: MissingField[]; onGo?: (step: number) => void }) {
  const steps = [...new Set(missing.map((m) => m.step))].sort((a, b) => a - b)
  return (
    <ul className={styles.missing}>
      {steps.map((n) => (
        <li key={n}>
          <span className={styles.missingStep}>
            {n}. {infoFormSteps[n - 1]}
            {onGo ? (
              <button type="button" className={styles.linkButton} onClick={() => onGo(n)}>
                Bu adıma git
              </button>
            ) : null}
          </span>
          <span className={styles.missingFields}>
            {missing
              .filter((m) => m.step === n)
              .map((m) => m.label)
              .join(', ')}
          </span>
        </li>
      ))}
    </ul>
  )
}
