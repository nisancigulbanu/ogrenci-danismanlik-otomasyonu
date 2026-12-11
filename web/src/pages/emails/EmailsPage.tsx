import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useSearchParams } from 'react-router'
import { emailsApi, emailTemplatesApi } from '../../api/emails'
import type { EmailBatchItem, EmailTemplateItem } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { Dialog } from '../../components/Dialog'
import { PageHeader } from '../../components/PageHeader'
import { Pagination } from '../../components/Pagination'
import { Spinner } from '../../components/Spinner'
import { TextField } from '../../components/TextField'
import tableStyles from '../../components/Table.module.css'
import { addressChoiceLabels, addressSourceLabels, batchSummary, emailStatusBadge, validateContent } from '../../lib/emails'
import { formatDateTimeWithYear } from '../../lib/format'
import { errorText } from '../appointments/useAppointmentMutation'
import { EmailContentFields } from './EmailContentFields'
import styles from './Emails.module.css'

type Tab = 'sent' | 'templates'
const PAGE_SIZE = 20

/**
 * Danışmanın mailleri (8.7): "Gönderilenler" (elle gönderilenler ve otomatik belge hatırlatmaları, alıcıların durumu) ve
 * "Şablonlar" (hazır şablonlar + danışmanın kendi şablonları). Mail, öğrenci listesinden ya da öğrenci detayından yazılır.
 */
export function EmailsPage() {
  const [searchParams, setSearchParams] = useSearchParams()
  const tab: Tab = searchParams.get('sekme') === 'sablonlar' ? 'templates' : 'sent'
  const tabs: { id: Tab; label: string }[] = [
    { id: 'sent', label: 'Gönderilenler' },
    { id: 'templates', label: 'Şablonlar' },
  ]
  const status = useQuery({ queryKey: ['emails', 'status'], queryFn: emailsApi.status, staleTime: 5 * 60 * 1000 })

  return (
    <>
      <PageHeader title="Mailler" description="Öğrencilerinize gönderdiğiniz mailler ve mail şablonlarınız" />
      {status.data && !status.data.enabled ? (
        <div className={styles.notice}>
          <Alert>Mail gönderimi şu anda kapalı; sistem yöneticisinin mail sunucusu ayarlarını yapması gerekiyor.</Alert>
        </div>
      ) : null}
      <div className={styles.tabs} role="tablist" aria-label="Mailler">
        {tabs.map((t) => (
          <button
            key={t.id}
            type="button"
            role="tab"
            aria-selected={tab === t.id}
            className={`${styles.tab} ${tab === t.id ? styles.tabActive : ''}`}
            onClick={() => setSearchParams(t.id === 'templates' ? { sekme: 'sablonlar' } : {}, { replace: true })}
          >
            {t.label}
          </button>
        ))}
      </div>
      {tab === 'sent' ? <SentEmails /> : <Templates />}
    </>
  )
}

function SentEmails() {
  const [page, setPage] = useState(1)
  const [openId, setOpenId] = useState<number | null>(null)
  const query = useQuery({
    queryKey: ['emails', 'list', page],
    queryFn: () => emailsApi.list(page, PAGE_SIZE),
    placeholderData: keepPreviousData,
    // Gönderilmeyi bekleyen varsa durum kendiliğinden güncellensin
    refetchInterval: (q) => (q.state.data?.items.some((b) => b.pendingCount > 0) ? 10_000 : false),
  })

  return (
    <Card>
      {query.isError ? <Alert>{errorText(query.error, 'Mailler yüklenemedi.')}</Alert> : null}
      {query.isPending ? <Spinner label="Mailler yükleniyor" /> : null}
      {query.data && query.data.items.length === 0 ? (
        <p className={styles.muted}>
          Henüz mail göndermediniz. Öğrencilerim sayfasından (filtrelere uyanlara) ya da öğrenci detayından mail gönderebilirsiniz.
        </p>
      ) : null}
      {query.data && query.data.items.length > 0 ? (
        <div className={tableStyles.scroll}>
          <table className={tableStyles.table}>
            <thead>
              <tr>
                <th scope="col">Tarih</th>
                <th scope="col">Konu</th>
                <th scope="col">Alıcılar</th>
                <th scope="col">Durum</th>
                <th scope="col">
                  <span className="visually-hidden">İşlemler</span>
                </th>
              </tr>
            </thead>
            <tbody>
              {query.data.items.map((b) => (
                <tr key={b.id}>
                  <td>{formatDateTimeWithYear(b.createdAt)}</td>
                  <td>
                    <div className={styles.itemTitle}>
                      {b.subject}
                      {b.kind === 'DeadlineReminder' ? <Badge tone="info">Otomatik hatırlatma</Badge> : null}
                    </div>
                  </td>
                  <td>
                    {b.studentCount} öğrenci
                    <div className={styles.muted}>{addressChoiceLabels[b.addressChoice]}</div>
                  </td>
                  <td>
                    <BatchBadge batch={b} />
                    <div className={styles.muted}>{batchSummary(b)}</div>
                  </td>
                  <td>
                    <Button variant="secondary" onClick={() => setOpenId(b.id)} aria-label={`${b.subject}: ayrıntı`}>
                      Ayrıntı
                    </Button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ) : null}
      {query.data ? <Pagination page={page} pageSize={PAGE_SIZE} totalCount={query.data.totalCount} itemLabel="gönderim" onPageChange={setPage} /> : null}
      {openId !== null ? <BatchDialog id={openId} onClose={() => setOpenId(null)} /> : null}
    </Card>
  )
}

function BatchBadge({ batch }: { batch: EmailBatchItem }) {
  if (batch.failedCount > 0) return <Badge tone="warning">Gönderilemeyen var</Badge>
  if (batch.pendingCount > 0) return <Badge>Gönderiliyor</Badge>
  return <Badge tone="success">Gönderildi</Badge>
}

/** Gönderim ayrıntısı: alanlarıyla yazılmış metin ve alıcıların durumu (gönderilemeyenler önce). */
function BatchDialog({ id, onClose }: { id: number; onClose: () => void }) {
  const query = useQuery({ queryKey: ['emails', 'detail', id], queryFn: () => emailsApi.get(id) })
  return (
    <Dialog title={query.data?.batch.subject ?? 'Gönderim'} onClose={onClose} size="large">
      {query.isError ? <Alert>{errorText(query.error, 'Gönderim yüklenemedi.')}</Alert> : null}
      {query.isPending ? <Spinner label="Yükleniyor" /> : null}
      {query.data ? (
        <div className={styles.form}>
          <p className={styles.muted}>
            {formatDateTimeWithYear(query.data.batch.createdAt)} · {addressChoiceLabels[query.data.batch.addressChoice]}
            {query.data.batch.categoryName ? ` · Belge kategorisi: ${query.data.batch.categoryName}` : ''}
          </p>
          <div className={styles.preview}>
            <pre className={styles.previewBody}>{query.data.body}</pre>
          </div>
          <div className={tableStyles.scroll}>
            <table className={tableStyles.table}>
              <thead>
                <tr>
                  <th scope="col">Öğrenci</th>
                  <th scope="col">Adres</th>
                  <th scope="col">Durum</th>
                </tr>
              </thead>
              <tbody>
                {query.data.messages.map((m) => {
                  const badge = emailStatusBadge(m.status)
                  return (
                    <tr key={m.id}>
                      <td>
                        {m.firstName} {m.lastName}
                        <div className={styles.muted}>{m.studentNumber}</div>
                      </td>
                      <td>
                        {m.toAddress}
                        <div className={styles.muted}>{addressSourceLabels[m.addressSource]}</div>
                      </td>
                      <td>
                        <Badge tone={badge.tone}>{badge.label}</Badge>
                        {m.status === 'Failed' ? <div className={styles.muted}>{m.attempts} deneme</div> : null}
                        {m.sentAt ? <div className={styles.muted}>{formatDateTimeWithYear(m.sentAt)}</div> : null}
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
        </div>
      ) : null}
    </Dialog>
  )
}

function Templates() {
  const status = useQuery({ queryKey: ['emails', 'status'], queryFn: emailsApi.status, staleTime: 5 * 60 * 1000 })
  const query = useQuery({ queryKey: ['email-templates'], queryFn: emailTemplatesApi.list })
  // null: kapalı; { template: undefined }: yeni; kopyalanan hazır şablon da "yeni"dir
  const [editing, setEditing] = useState<{ template?: EmailTemplateItem; copyOf?: EmailTemplateItem } | null>(null)
  const [deleting, setDeleting] = useState<EmailTemplateItem | null>(null)

  return (
    <Card title="Şablonlar" actions={<Button onClick={() => setEditing({})}>Yeni şablon</Button>}>
      {query.isError ? <Alert>{errorText(query.error, 'Şablonlar yüklenemedi.')}</Alert> : null}
      {query.isPending ? <Spinner label="Şablonlar yükleniyor" /> : null}
      <div className={styles.list}>
        {query.data?.map((t) => (
          <div key={t.key} className={styles.item}>
            <div className={styles.itemMain}>
              <div className={styles.itemTitle}>
                {t.name}
                {t.builtIn ? <Badge>Hazır</Badge> : null}
              </div>
              <span className={styles.muted}>Konu: {t.subject}</span>
              <pre className={styles.bodyText}>{t.body}</pre>
            </div>
            <div className={styles.actions}>
              {t.builtIn ? (
                <Button variant="secondary" onClick={() => setEditing({ copyOf: t })} aria-label={`${t.name}: kopyala ve düzenle`}>
                  Kopyala
                </Button>
              ) : (
                <>
                  <Button variant="secondary" onClick={() => setEditing({ template: t })} aria-label={`${t.name}: düzenle`}>
                    Düzenle
                  </Button>
                  <Button variant="secondary" onClick={() => setDeleting(t)} aria-label={`${t.name}: sil`}>
                    Sil
                  </Button>
                </>
              )}
            </div>
          </div>
        ))}
      </div>
      {editing ? (
        <TemplateDialog
          template={editing.template}
          copyOf={editing.copyOf}
          placeholders={status.data?.placeholders ?? []}
          onClose={() => setEditing(null)}
        />
      ) : null}
      {deleting ? <DeleteTemplateDialog template={deleting} onClose={() => setDeleting(null)} /> : null}
    </Card>
  )
}

function TemplateDialog({
  template,
  copyOf,
  placeholders,
  onClose,
}: {
  template?: EmailTemplateItem
  copyOf?: EmailTemplateItem
  placeholders: { key: string; label: string }[]
  onClose: () => void
}) {
  const queryClient = useQueryClient()
  const source = template ?? copyOf
  const [name, setName] = useState(template?.name ?? (copyOf ? `${copyOf.name} (kopya)` : ''))
  const [subject, setSubject] = useState(source?.subject ?? '')
  const [body, setBody] = useState(source?.body ?? '')
  const [errors, setErrors] = useState<{ name?: string; subject?: string; body?: string }>({})
  const mutation = useMutation({
    mutationFn: () => {
      const request = { name: name.trim(), subject, body }
      return template?.id ? emailTemplatesApi.update(template.id, request) : emailTemplatesApi.create(request)
    },
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['email-templates'] })
      onClose()
    },
  })

  const submit = () => {
    const next = { ...validateContent(subject, body), name: name.trim() ? undefined : 'Şablonun adını yazın.' }
    setErrors(next)
    if (!next.name && !next.subject && !next.body) mutation.mutate()
  }

  return (
    <Dialog title={template ? 'Şablonu düzenle' : 'Yeni şablon'} onClose={onClose} size="large" closeOnBackdrop={false}>
      <form
        className={styles.form}
        onSubmit={(e) => {
          e.preventDefault()
          submit()
        }}
        noValidate
      >
        <TextField
          label="Şablon adı"
          value={name}
          maxLength={100}
          onChange={(e) => {
            setName(e.target.value)
            setErrors((x) => ({ ...x, name: undefined }))
          }}
          error={errors.name}
        />
        <EmailContentFields
          subject={subject}
          body={body}
          onSubject={(v) => {
            setSubject(v)
            setErrors((x) => ({ ...x, subject: undefined }))
          }}
          onBody={(v) => {
            setBody(v)
            setErrors((x) => ({ ...x, body: undefined }))
          }}
          placeholders={placeholders}
          errors={errors}
        />
        {mutation.isError ? <Alert>{errorText(mutation.error, 'Şablon kaydedilemedi.')}</Alert> : null}
        <div className={styles.buttons}>
          <Button variant="secondary" type="button" onClick={onClose}>
            Vazgeç
          </Button>
          <Button type="submit" loading={mutation.isPending}>
            Kaydet
          </Button>
        </div>
      </form>
    </Dialog>
  )
}

function DeleteTemplateDialog({ template, onClose }: { template: EmailTemplateItem; onClose: () => void }) {
  const queryClient = useQueryClient()
  const mutation = useMutation({
    mutationFn: () => emailTemplatesApi.remove(template.id!),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['email-templates'] })
      onClose()
    },
  })
  return (
    <Dialog title="Şablonu sil" onClose={onClose} size="small">
      <div className={styles.form}>
        <p className={styles.text}>"{template.name}" şablonu silinecek. Bu şablonla gönderilmiş mailler silinmez.</p>
        {mutation.isError ? <Alert>{errorText(mutation.error, 'Şablon silinemedi.')}</Alert> : null}
        <div className={styles.buttons}>
          <Button variant="secondary" onClick={onClose}>
            Vazgeç
          </Button>
          <Button onClick={() => mutation.mutate()} loading={mutation.isPending}>
            Şablonu sil
          </Button>
        </div>
      </div>
    </Dialog>
  )
}
