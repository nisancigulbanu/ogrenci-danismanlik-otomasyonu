import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Mail } from 'lucide-react'
import { useState } from 'react'
import { emailsApi } from '../../api/emails'
import type { MyAdvisorEmails } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { Dialog } from '../../components/Dialog'
import { Spinner } from '../../components/Spinner'
import { TextArea } from '../../components/TextArea'
import { TextField } from '../../components/TextField'
import { emailStatusBadge, validateContent } from '../../lib/emails'
import { formatDateTimeWithYear } from '../../lib/format'
import { errorText } from '../appointments/useAppointmentMutation'
import styles from './Emails.module.css'

const SHOWN = 3

/**
 * Öğrenci ana sayfasında "Danışmanıma mailler" kartı (8.8). Öğrenci aktif danışmanına mail yazar (danışmanın kurumsal
 * adresine gider, yanıt öğrencinin okul adresine gelir) ve son yazdıklarının durumunu görür. Alıcıyı öğrenci seçmez;
 * danışmanı, günlük sınırı ve kapalı olma durumunu sunucu denetler.
 */
export function AdvisorEmailsCard() {
  const [composing, setComposing] = useState(false)
  const [showAll, setShowAll] = useState(false)
  const query = useQuery({ queryKey: ['emails', 'to-advisor'], queryFn: emailsApi.toAdvisor })
  const data = query.data
  const limitReached = data ? data.sentLast24Hours >= data.dailyLimit : false
  const canWrite = data ? data.enabled && data.advisorName !== null && !limitReached : false

  return (
    <Card
      title="Danışmanıma mailler"
      actions={
        <Button variant="secondary" onClick={() => setComposing(true)} disabled={!canWrite}>
          <Mail size={16} aria-hidden="true" /> Mail yaz
        </Button>
      }
    >
      {query.isError ? (
        <Alert>{errorText(query.error, 'Mailler yüklenemedi.')}</Alert>
      ) : query.isPending ? (
        <Spinner label="Mailler yükleniyor" />
      ) : (
        <>
          {!data!.enabled ? (
            <p className={styles.muted}>Mail gönderimi şu anda kapalı.</p>
          ) : data!.advisorName === null ? (
            <p className={styles.muted}>Atanmış bir danışmanınız olmadığı için mail gönderemezsiniz.</p>
          ) : limitReached ? (
            <p className={styles.muted}>
              Danışmanınıza 24 saat içinde en fazla {data!.dailyLimit} mail gönderebilirsiniz. Daha sonra yeniden deneyin.
            </p>
          ) : null}
          {data!.items.length === 0 ? (
            <p className={styles.muted}>Danışmanınıza sistemden henüz mail göndermediniz.</p>
          ) : (
            <div className={styles.list}>
              {(showAll ? data!.items : data!.items.slice(0, SHOWN)).map((m) => {
                const badge = emailStatusBadge(m.status)
                return (
                  <div key={m.id} className={styles.item}>
                    <div className={styles.itemMain}>
                      <div className={styles.itemTitle}>{m.subject}</div>
                      <span className={styles.muted}>
                        {formatDateTimeWithYear(m.createdAt)} · {m.advisorName}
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
          )}
          {data!.items.length > SHOWN && !showAll ? (
            <Button variant="secondary" onClick={() => setShowAll(true)}>
              Tümünü göster ({data!.items.length})
            </Button>
          ) : null}
        </>
      )}
      {composing && data ? <AdvisorEmailDialog info={data} onClose={() => setComposing(false)} /> : null}
    </Card>
  )
}

/** Danışmana mail yazma penceresi: konu ve metin; gönderilince mail sıraya alınır (arka planda gider). */
function AdvisorEmailDialog({ info, onClose }: { info: MyAdvisorEmails; onClose: () => void }) {
  const queryClient = useQueryClient()
  const [subject, setSubject] = useState('')
  const [body, setBody] = useState('')
  const [errors, setErrors] = useState<{ subject?: string; body?: string }>({})
  const send = useMutation({
    mutationFn: () => emailsApi.sendToAdvisor({ subject, body }),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['emails', 'to-advisor'] }),
  })

  if (send.isSuccess) {
    return (
      <Dialog title="Mail gönderildi" onClose={onClose} size="small">
        <div className={styles.form}>
          <p className={styles.text}>Mailiniz {info.advisorName} adlı danışmanınıza gönderilmek üzere sıraya alındı; birkaç dakika içinde gider.</p>
          <p className={styles.hint}>Danışmanınızın yanıtı okul mail adresinize gelir.</p>
          <div className={styles.buttons}>
            <Button onClick={onClose}>Tamam</Button>
          </div>
        </div>
      </Dialog>
    )
  }

  return (
    <Dialog title="Danışmanıma mail" onClose={onClose} closeOnBackdrop={false}>
      <form
        className={styles.form}
        onSubmit={(e) => {
          e.preventDefault()
          const next = validateContent(subject, body)
          setErrors(next)
          if (!next.subject && !next.body) send.mutate()
        }}
        noValidate
      >
        <div className={styles.summary}>
          <Badge tone="info">Alıcı</Badge>
          <span className={styles.text}>{info.advisorName}</span>
        </div>
        <TextField
          label="Konu"
          value={subject}
          maxLength={info.subjectMaxLength}
          error={errors.subject}
          onChange={(e) => {
            setSubject(e.target.value)
            setErrors((x) => ({ ...x, subject: undefined }))
          }}
        />
        <TextArea
          label="Metin"
          value={body}
          rows={8}
          maxLength={info.bodyMaxLength}
          error={errors.body}
          onChange={(e) => {
            setBody(e.target.value)
            setErrors((x) => ({ ...x, body: undefined }))
          }}
        />
        <p className={styles.hint}>
          Mail danışmanınızın kurumsal adresine gider; yanıtı okul mail adresinize gelir. 24 saatte en fazla {info.dailyLimit} mail
          gönderebilirsiniz (kalan: {Math.max(0, info.dailyLimit - info.sentLast24Hours)}).
        </p>
        {send.isError ? <Alert>{errorText(send.error, 'Mail gönderilemedi.')}</Alert> : null}
        <div className={styles.buttons}>
          <Button variant="secondary" type="button" onClick={onClose}>
            Vazgeç
          </Button>
          <Button type="submit" loading={send.isPending}>
            Gönder
          </Button>
        </div>
      </form>
    </Dialog>
  )
}
