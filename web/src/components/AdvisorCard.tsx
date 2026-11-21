import { Lock } from 'lucide-react'
import type { ReactNode } from 'react'
import type { AppointmentAdvisorInfo } from '../api/types'
import { advisorFullName } from '../lib/format'
import { Avatar } from './Avatar'
import styles from './AdvisorCard.module.css'

/**
 * Öğrencinin danışman kartı (tasarım 13). Danışman bilgisi OBİS'ten gelir: gri zemin + kilitli "OBS" etiketi (arayüz kuralı).
 * Randevu ekranında ve öğrenci ana sayfasında kullanılır; actions kartın altına bağlantı/düğme ekler.
 */
export function AdvisorCard({ advisor, actions }: { advisor: AppointmentAdvisorInfo; actions?: ReactNode }) {
  return (
    <section className={styles.card} aria-label="Danışmanınız">
      <Avatar name={`${advisor.firstName} ${advisor.lastName}`} size={56} />
      <div className={styles.main}>
        <span className={styles.label}>Danışmanınız</span>
        <span className={styles.name}>{advisorFullName(advisor)}</span>
        <span className={styles.meta}>
          {advisor.facultyName}, {advisor.departmentName} · {advisor.email}
        </span>
        {actions ? <div className={styles.actions}>{actions}</div> : null}
      </div>
      <span className={styles.obsChip}>
        <Lock size={12} aria-hidden="true" />
        OBS<span className="visually-hidden"> (salt okunur)</span>
      </span>
    </section>
  )
}
