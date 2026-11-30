import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { StyleSheet, View } from 'react-native'
import { ApiError } from '../api/client'
import { infoFormsApi } from '../api/infoForms'
import type { InfoFormResponse, ScholarshipItem, ScholarshipType } from '../api/types'
import { errorText } from '../hooks/mutations'
import { describeScholarship, kykConflictMessage, kykOptions, parseAmount } from '../lib/infoForm'
import { colors, fontSizes, radii, spacing } from '../theme'
import { ChoiceField, YesNoField } from './infoForm'
import { Dialog, DialogActions, EmptyText } from './kit'
import { Alert, AppText, Button, TextField } from './ui'

const myFormKey = ['info-form', 'mine']

/**
 * Burslarım (5.5; web'deki ScholarshipsEditor): her kurum ayrı satır. Satırlar formun "Kaydet"inden bağımsız,
 * eklenince/silinince hemen kaydedilir; form yeniden kaydedilince hiçbir satır kaybolmaz.
 * KYK Bursu ve KYK Öğrenim Kredisi aynı anda seçilemez.
 */
export function ScholarshipsEditor({ items }: { items: ScholarshipItem[] }) {
  const queryClient = useQueryClient()
  const [type, setType] = useState('')
  const [institution, setInstitution] = useState('')
  const [repayable, setRepayable] = useState('')
  const [amount, setAmount] = useState('')
  const [errors, setErrors] = useState<Record<string, string>>({})
  const [deleting, setDeleting] = useState<ScholarshipItem | null>(null)

  const hasKyk = items.some((i) => i.type !== 'Other')
  const typeOptions = [
    ...(hasKyk ? [] : kykOptions.map((o) => ({ value: o.type, label: o.label }))),
    { value: 'Other', label: 'Başka kurum, vakıf veya belediye' },
  ]
  const updateItems = (update: (items: ScholarshipItem[]) => ScholarshipItem[]) =>
    queryClient.setQueryData<InfoFormResponse>(myFormKey, (current) =>
      current ? { ...current, scholarships: update(current.scholarships) } : current,
    )

  const add = useMutation({
    mutationFn: () =>
      infoFormsApi.addScholarship({
        type: (type || null) as ScholarshipType | null,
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
  const remove = useMutation({
    mutationFn: (id: number) => infoFormsApi.removeScholarship(id),
    onSuccess: (_, id) => {
      updateItems((current) => current.filter((i) => i.id !== id))
      setDeleting(null)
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
    <View style={styles.container}>
      <AppText weight="semibold" style={styles.title} accessibilityRole="header">
        Burslarım
      </AppText>
      <AppText style={styles.muted}>Her kurumu ayrı satır olarak ekleyin. Satırlar eklendiği anda kaydedilir.</AppText>
      {items.length === 0 ? <EmptyText>Henüz burs veya kredi eklemediniz.</EmptyText> : null}
      {items.map((item) => (
        <View key={item.id} style={styles.row} testID="scholarship-row">
          <View style={styles.flex}>
            <AppText weight="semibold">{item.name}</AppText>
            <AppText style={styles.muted}>{describeScholarship(item)}</AppText>
          </View>
          <Button title="Sil" small variant="secondary" accessibilityLabel={`Sil: ${item.name}`} onPress={() => setDeleting(item)} />
        </View>
      ))}
      {hasKyk ? <AppText style={styles.muted}>{kykConflictMessage} Diğerini eklemek için önce mevcut KYK satırını silin.</AppText> : null}

      <View style={styles.addBox}>
        <ChoiceField label="Eklenecek burs türü" options={typeOptions} value={type} onChange={setType} error={errors.type} />
        {type === 'Other' ? (
          <>
            <TextField label="Kurum adı" value={institution} maxLength={200} onChangeText={setInstitution} error={errors.institutionName} />
            <YesNoField label="Geri ödemeli (kredi) mi?" value={repayable} onChange={setRepayable} error={errors.isRepayable} />
          </>
        ) : null}
        <TextField label="Aylık tutar (TL)" keyboardType="decimal-pad" value={amount} onChangeText={setAmount} error={errors.monthlyAmount} />
        {add.isError && !(add.error instanceof ApiError && add.error.fieldErrors) ? <Alert>{errorText(add.error, 'Burs eklenemedi.')}</Alert> : null}
        <Button title="Burs ekle" variant="secondary" onPress={submit} loading={add.isPending} />
      </View>

      {deleting ? (
        <Dialog title="Burs satırını sil" onClose={() => setDeleting(null)}>
          {remove.isError ? <Alert>{errorText(remove.error, 'Satır silinemedi.')}</Alert> : null}
          <AppText>{deleting.name} satırı silinecek.</AppText>
          <DialogActions
            confirmLabel="Satırı sil"
            onConfirm={() => remove.mutate(deleting.id)}
            onCancel={() => setDeleting(null)}
            loading={remove.isPending}
          />
        </Dialog>
      ) : null}
    </View>
  )
}

const styles = StyleSheet.create({
  container: { gap: spacing.sm },
  title: { fontSize: fontSizes.lg, color: colors.text },
  muted: { fontSize: fontSizes.sm, color: colors.textMuted },
  flex: { flex: 1 },
  row: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: spacing.sm,
    padding: spacing.md,
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: radii.md,
  },
  addBox: {
    gap: spacing.md,
    padding: spacing.md,
    borderWidth: 1,
    borderStyle: 'dashed',
    borderColor: colors.borderInput,
    borderRadius: radii.md,
  },
})
