import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { router, useLocalSearchParams } from 'expo-router'
import { useState } from 'react'
import { StyleSheet, View } from 'react-native'
import { emailsApi } from '../../../../api/emails'
import type { EmailAddressChoice, EmailPreview, EmailStatusInfo, EmailTemplateItem } from '../../../../api/types'
import { Badge, Card, ChipGroup, TextArea } from '../../../../components/kit'
import { Alert, AppText, Button, Loading, Screen, TextField } from '../../../../components/ui'
import { errorText } from '../../../../hooks/mutations'
import {
  addressChoiceOptions,
  addressSourceLabels,
  appendPlaceholder,
  BODY_MAX,
  SUBJECT_MAX,
  validateEmail,
  validateManualAddress,
} from '../../../../lib/emails'
import { colors, fontSizes, spacing } from '../../../../theme'

/**
 * Öğrenciye mail yazma (8.7; web'deki mail penceresi, yalnızca bu öğrenci). Şablon seçilebilir; önizleme doldurulmuş maili
 * gösterir, "Gönder" kuyruğa yazar (arka planda gider). Yetki (aktif danışman) ve sınırlar sunucuda denetlenir.
 * Gidecek adres(ler) otomatik görünür; danışman adresi elle de girebilir (8.8).
 */
export default function SendEmailScreen() {
  const { id } = useLocalSearchParams<{ id: string }>()
  const studentId = Number(id)
  const status = useQuery({ queryKey: ['emails', 'status'], queryFn: emailsApi.status, staleTime: 5 * 60 * 1000 })
  const templates = useQuery({ queryKey: ['email-templates'], queryFn: emailsApi.templates })

  if (status.isError || templates.isError) {
    return (
      <Screen inTabs>
        <Alert>{errorText(status.error ?? templates.error, 'Mail ekranı yüklenemedi.')}</Alert>
      </Screen>
    )
  }
  if (status.isPending || templates.isPending) return <Loading label="Yükleniyor" />
  return <EmailForm studentId={studentId} status={status.data} templates={templates.data} />
}

function EmailForm({ studentId, status, templates }: { studentId: number; status: EmailStatusInfo; templates: EmailTemplateItem[] }) {
  const queryClient = useQueryClient()
  const [templateKey, setTemplateKey] = useState('')
  const [subject, setSubject] = useState('')
  const [body, setBody] = useState('')
  const [addressChoice, setAddressChoice] = useState<EmailAddressChoice>('School')
  const [errors, setErrors] = useState<{ subject?: string; body?: string; manual?: string }>({})
  // Elle girilen adres; null ise kayıtlı adresler
  const [manualAddress, setManualAddress] = useState<string | null>(null)
  const recipients = useQuery({
    queryKey: ['emails', 'recipients', studentId, addressChoice],
    queryFn: () => emailsApi.recipients({ studentIds: [studentId], addressChoice }),
  })
  const addresses = recipients.data?.items[0]?.addresses ?? []
  const [preview, setPreview] = useState<EmailPreview>()

  const request = () => ({
    studentIds: [studentId],
    subject,
    body,
    addressChoice,
    templateKey: templateKey || null,
    manualAddress: manualAddress === null ? null : manualAddress.trim(),
  })
  const previewMutation = useMutation({ mutationFn: () => emailsApi.preview(request()), onSuccess: setPreview })
  const sendMutation = useMutation({
    mutationFn: () => emailsApi.send(request()),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['emails'] })
      router.back()
    },
  })

  const chooseTemplate = (key: string) => {
    setTemplateKey(key)
    const template = templates.find((t) => t.key === key)
    if (template) {
      setSubject(template.subject)
      setBody(template.body)
      setErrors({})
    }
  }

  const showPreview = () => {
    const next = { ...validateEmail(subject, body), manual: manualAddress === null ? undefined : validateManualAddress(manualAddress) }
    setErrors(next)
    if (!next.subject && !next.body && !next.manual) previewMutation.mutate()
  }

  if (preview) {
    return (
      <Screen inTabs>
        <Card title="Önizleme">
          {manualAddress !== null ? <Alert variant="info">{`Mail yalnızca elle girdiğiniz ${manualAddress.trim()} adresine gidecek.`}</Alert> : null}
          {preview.missingPersonalCount > 0 ? (
            <Alert variant="info">Öğrencinin bilgi formunda kişisel mail adresi yok; okul mailine gidecek.</Alert>
          ) : null}
          <AppText weight="semibold" style={styles.subject}>
            {preview.sampleSubject}
          </AppText>
          <AppText style={styles.body}>{preview.sampleBody}</AppText>
        </Card>
        {sendMutation.isError ? <Alert>{errorText(sendMutation.error, 'Mail gönderilemedi.')}</Alert> : null}
        <Button title="Gönder" onPress={() => sendMutation.mutate()} loading={sendMutation.isPending} disabled={!status.enabled} />
        <Button title="Düzenle" variant="secondary" onPress={() => setPreview(undefined)} />
      </Screen>
    )
  }

  return (
    <Screen inTabs>
      {!status.enabled ? <Alert>Mail gönderimi şu anda kapalı; sistem yöneticisinin mail sunucusu ayarlarını yapması gerekiyor.</Alert> : null}
      <Card>
        <ChipGroup
          label="Şablon"
          options={[{ value: '', label: 'Şablonsuz' }, ...templates.map((t) => ({ value: t.key, label: t.name }))]}
          value={templateKey}
          onChange={chooseTemplate}
        />
        <TextField
          label="Konu"
          value={subject}
          maxLength={SUBJECT_MAX}
          onChangeText={(text) => {
            setSubject(text)
            setErrors((e) => ({ ...e, subject: undefined }))
          }}
          error={errors.subject}
        />
        <TextArea
          label="Metin"
          value={body}
          maxLength={BODY_MAX}
          onChangeText={(text) => {
            setBody(text)
            setErrors((e) => ({ ...e, body: undefined }))
          }}
          error={errors.body}
        />
        <AppText style={styles.muted}>Alan ekle (gönderirken öğrencinin bilgisiyle doldurulur):</AppText>
        <View style={styles.row}>
          {status.placeholders.map((p) => (
            <Button
              key={p.key}
              title={`{${p.key}}`}
              small
              variant="secondary"
              accessibilityLabel={`${p.label} alanını ekle`}
              onPress={() => setBody((b) => appendPlaceholder(b, p.key))}
            />
          ))}
        </View>
        {manualAddress === null ? (
          <>
            <ChipGroup label="Gönderilecek adres" options={addressChoiceOptions} value={addressChoice} onChange={setAddressChoice} />
            <AppText weight="semibold">Gidecek adres</AppText>
            {recipients.isError ? <Alert>{errorText(recipients.error, 'Adresler yüklenemedi.')}</Alert> : null}
            {addresses.map((a) => (
              <View key={a.address} style={styles.row}>
                <AppText style={styles.address}>{a.address}</AppText>
                <Badge tone={a.source === 'Personal' ? 'info' : 'neutral'}>{addressSourceLabels[a.source]}</Badge>
              </View>
            ))}
            {recipients.data && recipients.data.missingPersonalCount > 0 ? (
              <AppText style={styles.muted}>Öğrencinin bilgi formunda kişisel mail adresi yok; okul mailine gider.</AppText>
            ) : null}
            <Button
              title="Adresi elle gir"
              small
              variant="secondary"
              onPress={() => {
                setManualAddress(addresses[0]?.address ?? '')
                setErrors((e) => ({ ...e, manual: undefined }))
              }}
            />
          </>
        ) : (
          <>
            <TextField
              label="Mail adresi"
              value={manualAddress}
              keyboardType="email-address"
              autoCapitalize="none"
              autoCorrect={false}
              onChangeText={(text) => {
                setManualAddress(text)
                setErrors((e) => ({ ...e, manual: undefined }))
              }}
              error={errors.manual}
            />
            <Alert variant="info">
              Mail yalnızca bu adrese gider. Adres öğrencinin kayıtlı adresi değilse sistemin bilmediği bir kutuya gider; doğru yazdığınızdan emin olun.
            </Alert>
            <Button title="Kayıtlı adreslere dön" small variant="secondary" onPress={() => setManualAddress(null)} />
          </>
        )}
        <AppText style={styles.muted}>
          Kişisel adres öğrencinin gönderdiği bilgi formundan alınır; yoksa okul mailine gider. Yanıtlar kurumsal adresinize gelir.
        </AppText>
      </Card>
      {previewMutation.isError ? <Alert>{errorText(previewMutation.error, 'Önizleme hazırlanamadı.')}</Alert> : null}
      <Button title="Önizle" onPress={showPreview} loading={previewMutation.isPending} />
    </Screen>
  )
}

const styles = StyleSheet.create({
  row: { flexDirection: 'row', flexWrap: 'wrap', gap: spacing.sm },
  muted: { fontSize: fontSizes.sm, color: colors.textMuted },
  address: { fontSize: fontSizes.md, color: colors.text, flexShrink: 1 },
  subject: { fontSize: fontSizes.lg, color: colors.text },
  body: { fontSize: fontSizes.md, color: colors.textSecondary, lineHeight: 21 },
})
