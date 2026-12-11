import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router'
import { emailsApi, emailTemplatesApi, type EmailContent, type EmailRecipients } from '../../api/emails'
import type { EmailAddressChoice, EmailBatchItem, EmailPreview } from '../../api/types'
import { Alert } from '../../components/Alert'
import { KvkkNote } from '../../components/KvkkNote'
import { Badge } from '../../components/Badge'
import { Button } from '../../components/Button'
import { Dialog } from '../../components/Dialog'
import { Select } from '../../components/Select'
import { Spinner } from '../../components/Spinner'
import { addressChoiceOptions, validateContent, validateManualAddress } from '../../lib/emails'
import { errorText } from '../appointments/useAppointmentMutation'
import { EmailContentFields } from './EmailContentFields'
import { RecipientAddresses } from './RecipientAddresses'
import styles from './Emails.module.css'

/**
 * Mail yazma penceresi (8.7). İki adımlı: önce şablon, konu, metin ve adres seçilir; "Önizle" alıcı sayısını, kişisel
 * adresi olmayanları ve ilk öğrenci için doldurulmuş maili gösterir; "Gönder" mailleri kuyruğa yazar (arka planda gider).
 * Alıcılar seçilen öğrenciler ya da öğrenci listesinin filtreleridir; yetki ve sınırlar sunucuda denetlenir.
 * Gidecek adresler pencerede otomatik görünür; tek öğrenciye yazarken adres elle de girilebilir (8.8).
 */
export function ComposeEmailDialog({
  recipients,
  scope,
  initialTemplateKey,
  onClose,
}: {
  recipients: EmailRecipients
  /** ör. "Ekrandaki filtrelere uyan 12 öğrenci" ya da öğrencinin adı */
  scope: string
  /** Açılışta otomatik seçilecek hazır veya kayıtlı şablon anahtarı (ör. "builtin:bilgi-formu") */
  initialTemplateKey?: string
  onClose: () => void
}) {
  const queryClient = useQueryClient()
  const status = useQuery({ queryKey: ['emails', 'status'], queryFn: emailsApi.status, staleTime: 5 * 60 * 1000 })
  const templates = useQuery({ queryKey: ['email-templates'], queryFn: emailTemplatesApi.list })
  const [templateKey, setTemplateKey] = useState<string | null>(null)
  const [subject, setSubject] = useState<string | null>(null)
  const [body, setBody] = useState<string | null>(null)
  const initialTemplate = initialTemplateKey ? templates.data?.find((t) => t.key === initialTemplateKey) : undefined
  const activeTemplateKey = templateKey ?? initialTemplate?.key ?? ''
  const activeSubject = subject ?? initialTemplate?.subject ?? ''
  const activeBody = body ?? initialTemplate?.body ?? ''
  const [addressChoice, setAddressChoice] = useState<EmailAddressChoice>('School')
  const [errors, setErrors] = useState<{ subject?: string; body?: string; manual?: string }>({})
  // Elle girilen adres (yalnızca tek öğrenci); null ise kayıtlı adresler
  const [manualAddress, setManualAddress] = useState<string | null>(null)
  const [preview, setPreview] = useState<EmailPreview>()
  const [sent, setSent] = useState<EmailBatchItem>()

  const content = (): EmailContent => ({
    subject: activeSubject,
    body: activeBody,
    addressChoice,
    templateKey: activeTemplateKey || null,
    manualAddress: manualAddress === null ? null : manualAddress.trim(),
  })
  const previewMutation = useMutation({ mutationFn: () => emailsApi.preview(recipients, content()), onSuccess: setPreview })
  const sendMutation = useMutation({
    mutationFn: () => emailsApi.send(recipients, content()),
    onSuccess: (batch) => {
      setSent(batch)
      void queryClient.invalidateQueries({ queryKey: ['emails'] })
    },
  })

  const chooseTemplate = (key: string) => {
    setTemplateKey(key)
    const template = templates.data?.find((t) => t.key === key)
    if (template) {
      setSubject(template.subject)
      setBody(template.body)
      setErrors({})
    } else if (!key) {
      setSubject('')
      setBody('')
    }
  }

  const showPreview = () => {
    const next = {
      ...validateContent(activeSubject, activeBody),
      manual: manualAddress === null ? undefined : validateManualAddress(manualAddress),
    }
    setErrors(next)
    if (!next.subject && !next.body && !next.manual) previewMutation.mutate()
  }

  if (sent) {
    return (
      <Dialog title="Mail gönderildi" onClose={onClose} size="small">
        <div className={styles.form}>
          <p className={styles.text}>
            Mail {sent.studentCount} öğrenciye ({sent.messageCount} adres) gönderilmek üzere sıraya alındı. Mailler birkaç dakika içinde
            gider.
          </p>
          <p className={styles.hint}>
            Gönderim durumunu <Link to="/mailler">Mailler</Link> sayfasından izleyebilirsiniz.
          </p>
          <div className={styles.buttons}>
            <Button onClick={onClose}>Tamam</Button>
          </div>
        </div>
      </Dialog>
    )
  }

  const disabled = status.data ? !status.data.enabled : false
  const builtIn = (templates.data ?? []).filter((t) => t.builtIn)
  const own = (templates.data ?? []).filter((t) => !t.builtIn)

  return (
    <Dialog title="Mail gönder" onClose={onClose} size="large" closeOnBackdrop={false}>
      {status.isPending || templates.isPending ? (
        <Spinner label="Yükleniyor" />
      ) : preview ? (
        <div className={styles.form}>
          <p className={styles.text}>
            <strong>{preview.studentCount} öğrenciye</strong> {preview.messageCount} mail gönderilecek.
          </p>
          {preview.missingPersonalCount > 0 ? (
            <Alert variant="info">
              {preview.missingPersonalCount} öğrencinin bilgi formunda kişisel mail adresi yok; bu öğrencilere okul mailinden gider.
            </Alert>
          ) : null}
          {manualAddress !== null ? (
            <Alert variant="info">Mail yalnızca elle girdiğiniz {manualAddress.trim()} adresine gidecek.</Alert>
          ) : null}
          <p className={styles.hint}>Örnek: {preview.sampleStudentName} için doldurulmuş hali</p>
          <div className={styles.preview}>
            <p className={styles.previewSubject}>{preview.sampleSubject}</p>
            <pre className={styles.previewBody}>{preview.sampleBody}</pre>
          </div>
          {sendMutation.isError ? <Alert>{errorText(sendMutation.error, 'Mail gönderilemedi.')}</Alert> : null}
          <div className={styles.buttons}>
            <Button variant="secondary" onClick={() => setPreview(undefined)}>
              Düzenle
            </Button>
            <Button onClick={() => sendMutation.mutate()} loading={sendMutation.isPending} disabled={disabled}>
              {preview.studentCount} öğrenciye gönder
            </Button>
          </div>
        </div>
      ) : (
        <form
          className={styles.form}
          onSubmit={(e) => {
            e.preventDefault()
            showPreview()
          }}
          noValidate
        >
          <div className={styles.summary}>
            <Badge tone="info">Alıcılar</Badge>
            <span className={styles.text}>{scope}</span>
          </div>
          {disabled ? (
            <Alert>Mail gönderimi şu anda kapalı; sistem yöneticisinin mail sunucusu ayarlarını yapması gerekiyor.</Alert>
          ) : null}
          {templates.isError ? <Alert>{errorText(templates.error, 'Şablonlar yüklenemedi.')}</Alert> : null}
          <Select
            label="Şablon"
            value={activeTemplateKey}
            onChange={(e) => chooseTemplate(e.target.value)}
            options={[
              { value: '', label: 'Şablonsuz yaz' },
              ...builtIn.map((t) => ({ value: t.key, label: `${t.name} (hazır)` })),
              ...own.map((t) => ({ value: t.key, label: t.name })),
            ]}
          />
          <EmailContentFields
            subject={activeSubject}
            body={activeBody}
            onSubject={(v) => {
              setSubject(v)
              setErrors((e) => ({ ...e, subject: undefined }))
            }}
            onBody={(v) => {
              setBody(v)
              setErrors((e) => ({ ...e, body: undefined }))
            }}
            placeholders={status.data?.placeholders ?? []}
            errors={errors}
          />
          <fieldset className={styles.choices} disabled={manualAddress !== null}>
            <legend>Gönderilecek adres</legend>
            {addressChoiceOptions.map((o) => (
              <label key={o.value} className={styles.choice}>
                <input
                  type="radio"
                  name="addressChoice"
                  value={o.value}
                  checked={addressChoice === o.value}
                  onChange={() => setAddressChoice(o.value)}
                />
                {o.label}
              </label>
            ))}
          </fieldset>
          <RecipientAddresses
            recipients={recipients}
            addressChoice={addressChoice}
            manual={manualAddress}
            manualError={errors.manual}
            onManualChange={(value) => {
              setManualAddress(value)
              setErrors((e) => ({ ...e, manual: undefined }))
            }}
          />
          <p className={styles.hint}>
            Kişisel adres öğrencinin gönderdiği bilgi formundan alınır; yoksa okul mailine gider. Her öğrenciye ayrı mail gider, öğrenciler
            birbirinin adresini görmez. Yanıtlar sizin kurumsal adresinize gelir.
          </p>
          <KvkkNote>Maile sağlık bilgisi gibi özel nitelikli kişisel veri yazmayın; gönderilen mailler 365 gün saklanır.</KvkkNote>
          {previewMutation.isError ? <Alert>{errorText(previewMutation.error, 'Önizleme hazırlanamadı.')}</Alert> : null}
          <div className={styles.buttons}>
            <Button variant="secondary" type="button" onClick={onClose}>
              Vazgeç
            </Button>
            <Button type="submit" loading={previewMutation.isPending}>
              Önizle
            </Button>
          </div>
        </form>
      )}
    </Dialog>
  )
}
