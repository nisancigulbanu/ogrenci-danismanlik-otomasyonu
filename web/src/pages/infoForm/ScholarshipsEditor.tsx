import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { ApiError } from '../../api/client'
import { infoFormsApi } from '../../api/infoForms'
import type { InfoFormResponse, ScholarshipItem, ScholarshipType } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Badge } from '../../components/Badge'
import { Button } from '../../components/Button'
import { Dialog } from '../../components/Dialog'
import { Select } from '../../components/Select'
import { TextField } from '../../components/TextField'
import { YesNoField } from '../../components/YesNoField'
import { describeScholarship, kykConflictMessage, kykOptions, parseAmount } from '../../lib/infoForm'
import { errorText } from '../appointments/useAppointmentMutation'
import styles from './InfoForm.module.css'

const myFormKey = ['info-form', 'mine']

/**
 * Burslarım (5.5): her kurum ayrı satır. Satırlar formun "Kaydet"inden bağımsız, eklenince/silinince hemen kaydedilir;
 * böylece form yeniden kaydedildiğinde hiçbir satır kaybolmaz. KYK Bursu ve KYK Öğrenim Kredisi aynı anda seçilemez.
 */
export function ScholarshipsEditor({ items }: { items: ScholarshipItem[] }) {
  const queryClient = useQueryClient()
  const [type, setType] = useState<ScholarshipType | ''>('')
  const [institution, setInstitution] = useState('')
  const [repayable, setRepayable] = useState('')
  const [amount, setAmount] = useState('')
  const [errors, setErrors] = useState<Record<string, string>>({})
  const [deleting, setDeleting] = useState<ScholarshipItem | null>(null)

  const hasKyk = items.some((i) => i.type !== 'Other')
  const typeOptions = [
    { value: '', label: 'Seçiniz' },
    ...kykOptions.filter(() => !hasKyk).map((o) => ({ value: o.type, label: o.label })),
    { value: 'Other', label: 'Başka kurum, vakıf veya belediye' },
  ]

  const updateItems = (update: (items: ScholarshipItem[]) => ScholarshipItem[]) =>
    queryClient.setQueryData<InfoFormResponse>(myFormKey, (current) =>
      current ? { ...current, scholarships: update(current.scholarships) } : current,
    )

  const add = useMutation({
    mutationFn: () =>
      infoFormsApi.addScholarship({
        type: type || null,
        institutionName: type === 'Other' ? institution : null,
        monthlyAmount: amount.trim() ? parseAmount(amount) : null,
        isRepayable: type === 'Other' && repayable ? repayable === 'true' : null,
      }),
    onSuccess: (item) => {
      updateItems((current) => [...current, item])
      setType('')
      setInstitution('')
      setRepayable('')
      setAmount('')
      setErrors({})
    },
    onError: (error) => {
      if (error instanceof ApiError && error.fieldErrors) setErrors(error.fieldErrors)
    },
  })

  const submit = () => {
    const found: Record<string, string> = {}
    if (!type) found.type = 'Burs türünü seçin.'
    if (type === 'Other' && !institution.trim()) found.institutionName = 'Kurum adı zorunludur.'
    if (type === 'Other' && !repayable) found.isRepayable = 'Burs mu kredi mi olduğunu seçin.'
    if (!amount.trim()) found.monthlyAmount = 'Aylık tutar zorunludur.'
    else if (Number.isNaN(parseAmount(amount)) || parseAmount(amount) <= 0) found.monthlyAmount = 'Geçerli bir tutar girin.'
    setErrors(found)
    if (Object.keys(found).length === 0) add.mutate()
  }

  return (
    <div className={styles.scholarships}>
      <h3 className={styles.subheading}>Burslarım</h3>
      <p className={styles.note}>Her kurumu ayrı satır olarak ekleyin. Satırlar eklendiği anda kaydedilir.</p>

      {items.length > 0 ? (
        <ul className={styles.rows} aria-label="Burs ve krediler">
          {items.map((item) => (
            <li key={item.id} className={styles.row}>
              <div>
                <strong>{item.name}</strong>
                <span className={styles.meta}> · {describeScholarship(item)}</span>
              </div>
              <Button variant="secondary" onClick={() => setDeleting(item)} aria-label={`Sil: ${item.name}`}>
                Sil
              </Button>
            </li>
          ))}
        </ul>
      ) : (
        <p className={styles.empty}>Henüz burs veya kredi eklemediniz.</p>
      )}
      {hasKyk ? <p className={styles.note}>{kykConflictMessage} Diğerini eklemek için önce mevcut KYK satırını silin.</p> : null}

      <div className={styles.addRow} role="group" aria-label="Burs ekle">
        <div className={styles.grid}>
          <Select
            label="Tür"
            options={typeOptions}
            value={type}
            onChange={(e) => setType(e.target.value as ScholarshipType | '')}
            error={errors.type}
          />
          <TextField label="Aylık tutar (TL)" inputMode="decimal" value={amount} onChange={(e) => setAmount(e.target.value)} error={errors.monthlyAmount} />
          {type === 'Other' ? (
            <>
              <TextField label="Kurum adı" value={institution} maxLength={200} onChange={(e) => setInstitution(e.target.value)} error={errors.institutionName} />
              <YesNoField
                label="Geri ödemeli (kredi) mi?"
                name="scholarship-repayable"
                value={repayable}
                onChange={setRepayable}
                error={errors.isRepayable}
              />
            </>
          ) : null}
        </div>
        {add.isError && !(add.error instanceof ApiError && add.error.fieldErrors) ? <Alert>{errorText(add.error, 'Burs eklenemedi.')}</Alert> : null}
        <div>
          <Button type="button" variant="secondary" onClick={submit} loading={add.isPending}>
            Burs ekle
          </Button>
        </div>
      </div>

      {deleting ? <DeleteDialog item={deleting} onClose={() => setDeleting(null)} onDeleted={(id) => updateItems((c) => c.filter((i) => i.id !== id))} /> : null}
    </div>
  )
}

function DeleteDialog({ item, onClose, onDeleted }: { item: ScholarshipItem; onClose: () => void; onDeleted: (id: number) => void }) {
  const remove = useMutation({
    mutationFn: () => infoFormsApi.removeScholarship(item.id),
    onSuccess: () => {
      onDeleted(item.id)
      onClose()
    },
  })
  return (
    <Dialog title="Burs satırını sil" onClose={onClose} size="small">
      <div className={styles.confirm}>
        {remove.isError ? <Alert>{errorText(remove.error, 'Satır silinemedi.')}</Alert> : null}
        <p>{item.name} satırı silinecek.</p>
        <div className={styles.confirmActions}>
          <Button variant="secondary" onClick={onClose}>
            Vazgeç
          </Button>
          <Button onClick={() => remove.mutate()} loading={remove.isPending}>
            Satırı sil
          </Button>
        </div>
      </div>
    </Dialog>
  )
}

/** Salt okunur liste (danışman ve bölüm başkanı). */
export function ScholarshipList({ items }: { items: ScholarshipItem[] }) {
  if (items.length === 0) return <p className={styles.empty}>Burs veya kredi satırı yok.</p>
  return (
    <ul className={styles.rows} aria-label="Burs ve krediler">
      {items.map((item) => (
        <li key={item.id} className={styles.row}>
          <div>
            <strong>{item.name}</strong>
            <span className={styles.meta}> · {describeScholarship(item)}</span>
          </div>
          <Badge tone={item.isRepayable ? 'neutral' : 'info'}>{item.isRepayable ? 'Kredi' : 'Burs'}</Badge>
        </li>
      ))}
    </ul>
  )
}
