import { useInfiniteQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Pressable, StyleSheet, View } from 'react-native'
import { emailsApi } from '../../api/emails'
import type { StudentEmailItem } from '../../api/types'
import { errorText } from '../../hooks/mutations'
import { emailPath } from '../../lib/advisorNav'
import { addressSourceLabels, emailStatusBadge } from '../../lib/emails'
import { formatLocalDate } from '../../lib/format'
import { go } from '../../lib/nav'
import { nextPageParam } from '../../lib/paging'
import { colors, fontSizes, spacing } from '../../theme'
import { Badge, Card, EmptyText, LoadMore } from '../kit'
import { Alert, AppText, Button, Loading } from '../ui'

/**
 * Öğrenci detayında mailler (8.7; 8.8'den beri öğrencinin danışmana yazdıkları da; web'deki "Gönderilen mailler" kartı). "Mail gönder" yalnızca bu öğrenciye
 * yazma ekranını açar; şablon yönetimi ve filtreli toplu gönderim web'dedir.
 */
export function EmailsSection({ studentId }: { studentId: number }) {
  const query = useInfiniteQuery({
    queryKey: ['emails', 'student', studentId],
    queryFn: ({ pageParam }) => emailsApi.forStudent(studentId, pageParam, 5),
    initialPageParam: 1,
    getNextPageParam: nextPageParam,
  })
  const items = query.data?.pages.flatMap((p) => p.items) ?? []
  const total = query.data?.pages[0]?.totalCount ?? 0
  return (
    <Card title="Mailler" actions={<Button title="Mail gönder" small onPress={() => go(emailPath(studentId))} />}>
      {query.isPending ? <Loading label="Mailler yükleniyor" /> : null}
      {query.isError ? <Alert>{errorText(query.error, 'Mailler yüklenemedi.')}</Alert> : null}
      {query.data && items.length === 0 ? <EmptyText>Bu öğrenciyle sistemden henüz mail yazışılmadı.</EmptyText> : null}
      {items.map((item) => (
        <EmailEntry key={item.id} item={item} />
      ))}
      <LoadMore shown={items.length} total={total} loading={query.isFetchingNextPage} onPress={() => void query.fetchNextPage()} />
    </Card>
  )
}

function EmailEntry({ item }: { item: StudentEmailItem }) {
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
        {item.kind === 'DeadlineReminder' ? <Badge tone="info">Otomatik hatırlatma</Badge> : null}
        {item.kind === 'StudentToAdvisor' ? <Badge tone="info">Öğrenciden</Badge> : null}
      </View>
      <AppText style={styles.muted}>
        {formatLocalDate(item.createdAt)} ·{' '}
        {item.kind === 'StudentToAdvisor' ? `Öğrenciden danışmana (${item.advisorName})` : `${addressSourceLabels[item.addressSource]} adres`}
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
