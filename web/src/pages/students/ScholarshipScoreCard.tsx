import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router'
import { scholarshipScoringApi } from '../../api/scholarshipScoring'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Card } from '../../components/Card'
import { Spinner } from '../../components/Spinner'
import tableStyles from '../../components/Table.module.css'
import { errorText } from '../appointments/useAppointmentMutation'
import styles from './ScholarshipScoreCard.module.css'

/**
 * Burs (yemek bursu) puanı, kategori kategori döküm (5.7). Danışman ve bölüm başkanı görür; öğrenci görmez.
 * Puan sunucuda her istekte formdan, burs satırlarından, OBİS verisinden ve bölüm ayarlarından hesaplanır.
 */
export function ScholarshipScoreCard({ studentId, canEditSettings }: { studentId: number; canEditSettings: boolean }) {
  const query = useQuery({ queryKey: ['scholarship-score', studentId], queryFn: () => scholarshipScoringApi.score(studentId) })
  if (query.isError) {
    return (
      <Card title="Burs puanı">
        <Alert>{errorText(query.error, 'Burs puanı yüklenemedi.')}</Alert>
      </Card>
    )
  }
  if (query.isPending) {
    return (
      <Card title="Burs puanı">
        <Spinner label="Burs puanı yükleniyor" />
      </Card>
    )
  }
  const score = query.data
  return (
    <Card title="Burs puanı">
      <div className={styles.summary}>
        {score.total !== null ? (
          <p className={styles.total} aria-label={`Toplam puan ${score.total} / 100`}>
            <strong>{score.total}</strong> / 100
          </p>
        ) : null}
        <ul className={styles.badges} aria-label="Burs durumu">
          {score.needsMealScholarship === true ? (
            <li>
              <Badge tone="info">Yemek bursu ihtiyacı var</Badge>
            </li>
          ) : null}
          {score.needsMealScholarship === false ? (
            <li>
              <Badge tone="neutral">Eşiğin ({score.threshold}) altında</Badge>
            </li>
          ) : null}
          {score.priorityGroups.map((group) => (
            <li key={group}>
              <Badge tone="success">Öncelikli: {group}</Badge>
            </li>
          ))}
          {score.warnings.map((warning) => (
            <li key={warning}>
              <Badge tone="warning">{warning}</Badge>
            </li>
          ))}
        </ul>
      </div>

      {score.reason ? (
        <p className={styles.reason}>
          {score.reason}{' '}
          {canEditSettings && score.categories.length > 0 ? <Link to="/ayarlar">Ayarlara git</Link> : null}
        </p>
      ) : null}

      {score.categories.length > 0 ? (
        <table className={tableStyles.table}>
          <thead>
            <tr>
              <th scope="col">Kategori</th>
              <th scope="col">Puan</th>
              <th scope="col">Açıklama</th>
            </tr>
          </thead>
          <tbody>
            {score.categories.map((c) => (
              <tr key={c.code}>
                <td>
                  {c.code}. {c.title}
                </td>
                <td className={styles.points}>
                  {c.points ?? '—'} / {c.max}
                </td>
                <td>{c.detail}</td>
              </tr>
            ))}
            {score.priorityBonus > 0 ? (
              <tr>
                <td>Öncelikli grup ek puanı</td>
                <td className={styles.points}>+{score.priorityBonus}</td>
                <td>{score.priorityGroups.join(', ')} (toplam en fazla 100)</td>
              </tr>
            ) : null}
          </tbody>
        </table>
      ) : null}
    </Card>
  )
}
