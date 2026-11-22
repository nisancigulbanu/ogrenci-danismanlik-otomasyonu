import { useInfiniteQuery, useMutation, useQueryClient } from '@tanstack/react-query'
import { router, type Href } from 'expo-router'
import { useState } from 'react'
import { Pressable, StyleSheet, View } from 'react-native'
import { notificationsApi } from '../api/notifications'
import { useAuth } from '../auth/AuthContext'
import { areaFor } from '../auth/paths'
import type { NotificationItem } from '../api/types'
import { errorText } from '../hooks/mutations'
import { useSyncSummaryWithList } from '../hooks/notifications'
import { useRefreshOnFocus } from '../hooks/useRefreshOnFocus'
import { mobileRouteFor } from '../lib/notificationLinks'
import { formatNotificationTime } from '../lib/notifications'
import { nextPageParam } from '../lib/paging'
import { colors, fontSizes, radii, spacing } from '../theme'
import { Badge, Card, EmptyText, LoadMore } from './kit'
import { Alert, AppText, Button, Loading, Screen } from './ui'

const PAGE_SIZE = 20

/**
 * Bildirimler (rapor F12, web'deki NotificationsPage). Dokunulan bildirim okundu işaretlenir ve mobilde karşılığı
 * olan ekrana gidilir; karşılığı yoksa burada kalınır. Öğrenci ve danışman aynı ekranı kullanır.
 */
export function NotificationsScreen() {
  const [unreadOnly, setUnreadOnly] = useState(false)
  const queryClient = useQueryClient()
  const { user } = useAuth()
  const query = useInfiniteQuery({
    queryKey: ['notifications', 'page', unreadOnly],
    queryFn: ({ pageParam }) => notificationsApi.list(unreadOnly, pageParam, PAGE_SIZE),
    initialPageParam: 1,
    getNextPageParam: nextPageParam,
  })
  const refresh = () => queryClient.invalidateQueries({ queryKey: ['notifications'] })
  useRefreshOnFocus(query.refetch)
  useSyncSummaryWithList(query.dataUpdatedAt)
  const markRead = useMutation({ mutationFn: notificationsApi.markRead, onSuccess: refresh })
  const markAllRead = useMutation({ mutationFn: notificationsApi.markAllRead, onSuccess: refresh })

  const open = (item: NotificationItem) => {
    if (!item.isRead) markRead.mutate(item.id)
    const route = mobileRouteFor(item.link, user ? areaFor(user) : 'student')
    // withAnchor: hedef başka sekmenin Stack'indeyse altına listesi eklenir (lib/nav.go ile aynı neden)
    if (route) router.navigate(route as Href, { withAnchor: true })
  }

  if (query.isPending) return <Loading label="Bildirimler yükleniyor" />
  const items = query.data?.pages.flatMap((p) => p.items) ?? []
  const first = query.data?.pages[0]
  const unreadCount = first?.unreadCount ?? 0

  return (
    <Screen inTabs refreshing={query.isRefetching && !query.isFetchingNextPage} onRefresh={() => void query.refetch()}>
      <View style={styles.filters} accessibilityRole="tablist" accessibilityLabel="Bildirim filtresi">
        <Filter label="Tümü" active={!unreadOnly} onPress={() => setUnreadOnly(false)} />
        <Filter label={`Okunmamış${first ? ` (${unreadCount})` : ''}`} active={unreadOnly} onPress={() => setUnreadOnly(true)} />
      </View>
      {unreadCount > 0 ? (
        <Button title="Tümünü okundu işaretle" variant="secondary" onPress={() => markAllRead.mutate()} loading={markAllRead.isPending} />
      ) : null}
      {query.isError ? <Alert>{errorText(query.error, 'Bildirimler yüklenemedi.')}</Alert> : null}
      {markAllRead.isError ? <Alert>{errorText(markAllRead.error, 'Bildirimler işaretlenemedi.')}</Alert> : null}

      <Card>
        {items.length === 0 && !query.isError ? (
          <EmptyText>{unreadOnly ? 'Okunmamış bildiriminiz yok.' : 'Bildiriminiz yok.'}</EmptyText>
        ) : null}
        {items.map((item, i) => (
          <Pressable
            key={item.id}
            accessibilityRole="button"
            accessibilityLabel={`${item.isRead ? '' : 'Yeni. '}${item.title}. ${item.body}. ${formatNotificationTime(item.updatedAt)}`}
            onPress={() => open(item)}
            style={({ pressed }) => [styles.item, i < items.length - 1 && styles.divider, !item.isRead && styles.unread, pressed && styles.pressed]}
          >
            <View style={styles.itemTop}>
              <AppText weight={item.isRead ? 'medium' : 'semibold'} style={styles.title}>
                {item.title}
              </AppText>
              {item.isRead ? null : <Badge tone="info">Yeni</Badge>}
            </View>
            <AppText style={styles.body}>{item.body}</AppText>
            <AppText style={styles.time}>{formatNotificationTime(item.updatedAt)}</AppText>
          </Pressable>
        ))}
      </Card>
      <LoadMore shown={items.length} total={first?.totalCount ?? 0} loading={query.isFetchingNextPage} onPress={() => void query.fetchNextPage()} />
    </Screen>
  )
}

function Filter({ label, active, onPress }: { label: string; active: boolean; onPress: () => void }) {
  return (
    <Pressable accessibilityRole="tab" accessibilityState={{ selected: active }} onPress={onPress} style={[styles.filter, active && styles.filterActive]}>
      <AppText weight={active ? 'semibold' : 'regular'} style={active ? styles.filterTextActive : styles.filterText}>
        {label}
      </AppText>
    </Pressable>
  )
}

const styles = StyleSheet.create({
  filters: { flexDirection: 'row', gap: spacing.sm },
  filter: {
    minHeight: 44,
    justifyContent: 'center',
    paddingHorizontal: spacing.lg,
    borderRadius: radii.md,
    borderWidth: 1,
    borderColor: colors.borderInput,
    backgroundColor: colors.surface,
  },
  filterActive: { backgroundColor: colors.primarySoft, borderColor: colors.primary },
  filterText: { color: colors.text },
  filterTextActive: { color: colors.primary },
  item: { gap: 2, paddingVertical: spacing.md, paddingHorizontal: spacing.sm, borderRadius: radii.sm },
  divider: { borderBottomWidth: 1, borderBottomColor: colors.divider },
  unread: { backgroundColor: colors.primarySoft },
  pressed: { opacity: 0.7 },
  itemTop: { flexDirection: 'row', alignItems: 'center', gap: spacing.sm },
  title: { flex: 1, fontSize: fontSizes.md },
  body: { fontSize: fontSizes.md, color: colors.textSecondary },
  time: { fontSize: fontSizes.xs, color: colors.textMuted },
})
