import { useQuery } from '@tanstack/react-query'
import { emailsApi, type EmailRecipients } from '../../api/emails'
import type { EmailAddressChoice, EmailAddressSource } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Spinner } from '../../components/Spinner'
import { TextField } from '../../components/TextField'
import { addressSourceLabels } from '../../lib/emails'
import { errorText } from '../appointments/useAppointmentMutation'
import styles from './Emails.module.css'

const sourceTone: Record<EmailAddressSource, 'neutral' | 'info' | 'warning'> = {
  School: 'neutral',
  Personal: 'info',
  Manual: 'warning',
}

/**
 * Mail penceresinde gidecek adresler (8.8). Seçilen adres türüne göre her öğrencinin adres(ler)i sunucudan otomatik
 * gelir (okul = OBİS, kişisel = gönderilmiş bilgi formu; formu yoksa okul adresine düşer). Tek öğrenciye yazarken
 * danışman adresi elle de girebilir: manual null değilse liste yerine adres alanı gösterilir ve mail yalnızca oraya gider.
 */
export function RecipientAddresses({
  recipients,
  addressChoice,
  manual,
  manualError,
  onManualChange,
}: {
  recipients: EmailRecipients
  addressChoice: EmailAddressChoice
  /** Elle girilen adres; null ise kayıtlı adresler kullanılır. */
  manual: string | null
  manualError?: string
  onManualChange: (value: string | null) => void
}) {
  const single = 'studentIds' in recipients && recipients.studentIds.length === 1
  const query = useQuery({
    queryKey: ['emails', 'recipients', recipients, addressChoice],
    queryFn: () => emailsApi.recipients(recipients, addressChoice),
  })

  if (manual !== null) {
    return (
      <div className={styles.recipients}>
        <TextField
          label="Mail adresi"
          type="email"
          value={manual}
          error={manualError}
          hint="Mail yalnızca bu adrese gider."
          placeholder="ad@ornek.com"
          onChange={(e) => onManualChange(e.target.value)}
        />
        <Alert variant="info">
          Bu adres öğrencinin kayıtlı adresi değilse mail sistemin bilmediği bir kutuya gider. Adresi doğru yazdığınızdan emin olun.
        </Alert>
        <button type="button" className={styles.linkButton} onClick={() => onManualChange(null)}>
          Kayıtlı adreslere dön
        </button>
      </div>
    )
  }

  const list = query.data
  return (
    <div className={styles.recipients}>
      <div className={styles.recipientsHeader}>
        <span className={styles.text}>Gidecek adresler</span>
        {list ? (
          <span className={styles.muted}>
            {list.studentCount} öğrenci · {list.messageCount} mail
          </span>
        ) : null}
      </div>
      {query.isError ? (
        <Alert>{errorText(query.error, 'Adresler yüklenemedi.')}</Alert>
      ) : !list ? (
        <Spinner label="Adresler yükleniyor" />
      ) : (
        <>
          <ul className={styles.recipientList} aria-label="Gidecek adresler">
            {list.items.map((r) => (
              <li key={r.studentId} className={styles.recipientRow}>
                <span className={styles.recipientName}>
                  {r.firstName} {r.lastName} <span className={styles.muted}>{r.studentNumber}</span>
                </span>
                <span className={styles.recipientAddresses}>
                  {r.addresses.map((a) => (
                    <span key={a.address} className={styles.recipientAddress}>
                      {a.address} <Badge tone={sourceTone[a.source]}>{addressSourceLabels[a.source]}</Badge>
                    </span>
                  ))}
                </span>
              </li>
            ))}
          </ul>
          {list.missingPersonalCount > 0 ? (
            <p className={styles.hint}>
              {list.missingPersonalCount} öğrencinin bilgi formunda kişisel mail adresi yok; bu öğrencilere okul mailinden gider.
            </p>
          ) : null}
          {single ? (
            <button
              type="button"
              className={styles.linkButton}
              onClick={() => onManualChange(list.items[0]?.addresses[0]?.address ?? '')}
            >
              Adresi elle gir
            </button>
          ) : null}
        </>
      )}
    </div>
  )
}
