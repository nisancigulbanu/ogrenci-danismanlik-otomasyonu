import { useQuery } from '@tanstack/react-query'
import { Mail } from 'lucide-react'
import { useState } from 'react'
import { emailsApi } from '../../api/emails'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { Pagination } from '../../components/Pagination'
import { Spinner } from '../../components/Spinner'
import { addressSourceLabels, emailStatusBadge } from '../../lib/emails'
import { formatDateTimeWithYear } from '../../lib/format'
import { errorText } from '../appointments/useAppointmentMutation'
import { ComposeEmailDialog } from './ComposeEmailDialog'
import styles from './Emails.module.css'

const PAGE_SIZE = 5

/**
 * Öğrenci detayında mailler (8.7; 8.8'den beri öğrencinin danışmana yazdıkları da). Danışman buradan öğrenciye mail yazar; bölüm başkanı (readOnly) yalnızca
 * görür. Liste öğrenciye giden doldurulmuş mailleri gösterir (otomatik belge hatırlatmaları dahil); yetki sunucuda.
 */
export function StudentEmailsCard({ studentId, studentName, readOnly }: { studentId: number; studentName: string; readOnly: boolean }) {
  const [page, setPage] = useState(1)
  const [composing, setComposing] = useState(false)
  const query = useQuery({
    queryKey: ['emails', 'student', studentId, page],
    queryFn: () => emailsApi.forStudent(studentId, page, PAGE_SIZE),
  })

  return (
    <Card
      title="Mailler"
      actions={
        readOnly ? undefined : (
          <Button variant="secondary" onClick={() => setComposing(true)}>
            <Mail size={16} aria-hidden="true" /> Mail gönder
          </Button>
        )
      }
    >
      {query.isError ? (
        <Alert>{errorText(query.error, 'Mailler yüklenemedi.')}</Alert>
      ) : query.isPending ? (
        <Spinner label="Mailler yükleniyor" />
      ) : query.data.items.length === 0 ? (
        <p className={styles.muted}>Bu öğrenciyle sistemden henüz mail yazışılmadı.</p>
      ) : (
        <>
          <div className={styles.list}>
            {query.data.items.map((m) => {
              const badge = emailStatusBadge(m.status)
              return (
                <div key={m.id} className={styles.item}>
                  <div className={styles.itemMain}>
                    <div className={styles.itemTitle}>
                      {m.subject}
                      {m.kind === 'DeadlineReminder' ? <Badge tone="info">Otomatik hatırlatma</Badge> : null}
                      {m.kind === 'StudentToAdvisor' ? <Badge tone="info">Öğrenciden</Badge> : null}
                    </div>
                    <span className={styles.muted}>
                      {m.kind === 'StudentToAdvisor'
                        ? `${formatDateTimeWithYear(m.createdAt)} · Öğrenciden danışmana (${m.advisorName}): ${m.toAddress}`
                        : `${formatDateTimeWithYear(m.createdAt)} · ${m.advisorName} · ${addressSourceLabels[m.addressSource]} adres: ${m.toAddress}`}
                    </span>
                    <details>
                      <summary className={styles.muted}>Metni göster</summary>
                      <pre className={styles.bodyText}>{m.body}</pre>
                    </details>
                  </div>
                  <Badge tone={badge.tone}>{badge.label}</Badge>
                </div>
              )
            })}
          </div>
          <Pagination page={page} pageSize={PAGE_SIZE} totalCount={query.data.totalCount} itemLabel="mail" onPageChange={setPage} />
        </>
      )}
      {composing ? (
        <ComposeEmailDialog recipients={{ studentIds: [studentId] }} scope={studentName} onClose={() => setComposing(false)} />
      ) : null}
    </Card>
  )
}
