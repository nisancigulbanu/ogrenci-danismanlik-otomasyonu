import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Pressable, StyleSheet, View } from 'react-native'
import { emailsApi } from '../../api/emails'
import type { MyAdvisorEmails, SentToAdvisorItem } from '../../api/types'
import { Badge, Card, EmptyText, TextArea } from '../../components/kit'
import { Alert, AppText, Button, Loading, Screen, TextField } from '../../components/ui'
import { errorText } from '../../hooks/mutations'
import { useRefreshOnFocus } from '../../hooks/useRefreshOnFocus'
import { emailStatusBadge, validateEmail } from '../../lib/emails'
import { formatLocalDate } from '../../lib/format'
import { colors, fontSizes, spacing } from '../../theme'

/**
 * Öğrencinin danışmanına mail yazması (8.8; web'de ana sayfadaki "Danışmanıma mailler" kartı). Mail aktif danışmanın
 * kurumsal adresine gider, yanıtı öğrencinin okul adresine gelir. Danışman, günlük sınır ve kapalı olma sunucuda denetlenir.
 */
export default function AdvisorMailScreen() {
  const query = useQuery({ queryKey: ['emails', 'to-advisor'], queryFn: emailsApi.toAdvisor })
  useRefreshOnFocus(query.refetch)

  if (query.isPending) return <Loading label="Yükleniyor" />
  if (query.isError) {
    return (
      <Screen inTabs>
        <Alert>{errorText(query.error, 'Mailler yüklenemedi.')}</Alert>
      </Screen>
    )
  }
  return (
    <Screen inTabs refreshing={query.isRefetching} onRefresh={() => void query.refetch()}>
      <MailForm info={query.data} />
      <Card title="Gönderdiklerim">
        {query.data.items.length === 0 ? <EmptyText>Danışmanınıza sistemden henüz mail göndermediniz.</EmptyText> : null}
        {query.data.items.map((item) => (
          <SentEntry key={item.id} item={item} />
        ))}
      </Card>
    </Screen>
  )
}

function MailForm({ info }: { info: MyAdvisorEmails }) {
  const queryClient = useQueryClient()
  const [subject, setSubject] = useState('')
  const [body, setBody] = useState('')
  const [errors, setErrors] = useState<{ subject?: string; body?: string }>({})
  const [sent, setSent] = useState(false)
  const send = useMutation({
    mutationFn: () => emailsApi.sendToAdvisor({ subject, body }),
    onSuccess: async () => {
      setSubject('')
      setBody('')
      setSent(true)
      await queryClient.invalidateQueries({ queryKey: ['emails', 'to-advisor'] })
    },
  })

  const blocked = !info.enabled
    ? 'Mail gönderimi şu anda kapalı.'
    : info.advisorName === null
      ? 'Atanmış bir danışmanınız olmadığı için mail gönderemezsiniz.'
      : info.sentLast24Hours >= info.dailyLimit
        ? `Danışmanınıza 24 saat içinde en fazla ${info.dailyLimit} mail gönderebilirsiniz. Daha sonra yeniden deneyin.`
        : null

  const submit = () => {
    const next = validateEmail(subject, body)
    setErrors(next)
    setSent(false)
    if (!next.subject && !next.body) send.mutate()
  }

  return (
    <Card title="Danışmanıma mail">
      {info.advisorName ? <AppText style={styles.muted}>Alıcı: {info.advisorName}</AppText> : null}
      {blocked ? <Alert variant="info">{blocked}</Alert> : null}
      {sent ? <Alert variant="info">Mailiniz sıraya alındı; birkaç dakika içinde gider.</Alert> : null}
      <TextField
        label="Konu"
        value={subject}
        maxLength={info.subjectMaxLength}
        onChangeText={(text) => {
          setSubject(text)
          setErrors((e) => ({ ...e, subject: undefined }))
        }}
        error={errors.subject}
      />
      <TextArea
        label="Metin"
        value={body}
        maxLength={info.bodyMaxLength}
        onChangeText={(text) => {
          setBody(text)
          setErrors((e) => ({ ...e, body: undefined }))
        }}
        error={errors.body}
      />
      <AppText style={styles.muted}>
        Yanıt okul mail adresinize gelir. 24 saatte en fazla {info.dailyLimit} mail (kalan:{' '}
        {Math.max(0, info.dailyLimit - info.sentLast24Hours)}).
      </AppText>
      {send.isError ? <Alert>{errorText(send.error, 'Mail gönderilemedi.')}</Alert> : null}
      <Button title="Gönder" onPress={submit} loading={send.isPending} disabled={blocked !== null} />
    </Card>
  )
}

function SentEntry({ item }: { item: SentToAdvisorItem }) {
  const [open, setOpen] = useState(false)
  const badge = emailStatusBadge(item.status)
  return (
    <Pressable
      style={styles.item}
      onPress={() => setOpen((o) => !o)}
      accessibilityRole="button"
      accessibilityState={{ expanded: open }}
      accessibilityLabel={`${item.subject}, ${badge.label}. ${open ? 'Metni gizle' : 'Metni göster'}`}
    >
      <View style={styles.row}>
        <AppText weight="semibold" style={styles.subject}>
          {item.subject}
        </AppText>
        <Badge tone={badge.tone}>{badge.label}</Badge>
      </View>
      <AppText style={styles.muted}>
        {formatLocalDate(item.createdAt)} · {item.advisorName}
      </AppText>
      {open ? <AppText style={styles.body}>{item.body}</AppText> : null}
    </Pressable>
  )
}

const styles = StyleSheet.create({
  item: { gap: 2, paddingVertical: spacing.sm, borderTopWidth: 1, borderTopColor: colors.border },
  row: { flexDirection: 'row', alignItems: 'center', flexWrap: 'wrap', gap: spacing.sm },
  subject: { fontSize: fontSizes.md, color: colors.text },
  muted: { fontSize: fontSizes.sm, color: colors.textMuted },
  body: { fontSize: fontSizes.md, color: colors.textSecondary, marginTop: spacing.xs },
})
