import { useInfiniteQuery, useMutation } from '@tanstack/react-query'
import { useState } from 'react'
import { Pressable, StyleSheet } from 'react-native'
import { documentsApi, openDocument } from '../../api/documents'
import type { DocumentView } from '../../api/types'
import { DocumentCard, ReviewActions } from '../../components/DocumentCard'
import { Card, ChipGroup, EmptyText, LoadMore } from '../../components/kit'
import { Alert, AppText, Loading, Screen } from '../../components/ui'
import { errorText } from '../../hooks/mutations'
import { useRefreshOnFocus } from '../../hooks/useRefreshOnFocus'
import { studentPath } from '../../lib/advisorNav'
import { nextPageParam } from '../../lib/paging'
import { colors, fontSizes } from '../../theme'
import { go } from '../../lib/nav'

const PAGE_SIZE = 10

const views: { value: Exclude<DocumentView, 'All'>; label: string; empty: string }[] = [
  { value: 'Pending', label: 'İncelenecek', empty: 'İncelenmeyi bekleyen belge yok.' },
  { value: 'Reviewed', label: 'İncelenmiş', empty: 'Henüz incelenmiş belge yok.' },
]

/**
 * Danışmanın belgeleri (web'deki AdvisorDocumentsPage; sekme çubuğunda yok, ana sayfadan ve "belge yüklendi"
 * bildiriminden açılır, K-94). Yalnızca aktif öğrencilerin belgeleri; inceleme düğmelerini sunucu (canReview) belirler.
 */
export default function AdvisorDocuments() {
  const [view, setView] = useState<Exclude<DocumentView, 'All'>>('Pending')
  const current = views.find((v) => v.value === view) ?? views[0]
  const query = useInfiniteQuery({
    queryKey: ['documents', view],
    queryFn: ({ pageParam }) => documentsApi.list(view, pageParam, PAGE_SIZE),
    initialPageParam: 1,
    getNextPageParam: nextPageParam,
  })
  useRefreshOnFocus(query.refetch)
  const open = useMutation({ mutationFn: openDocument })
  const items = query.data?.pages.flatMap((p) => p.items) ?? []
  const total = query.data?.pages[0]?.totalCount ?? 0

  return (
    <Screen inTabs refreshing={query.isRefetching && !query.isFetchingNextPage} onRefresh={() => void query.refetch()}>
      <ChipGroup label="Görünüm" options={views.map(({ value, label }) => ({ value, label }))} value={view} onChange={setView} />
      {query.isError ? <Alert>{errorText(query.error, 'Belgeler yüklenemedi.')}</Alert> : null}
      {open.isError ? <Alert>{errorText(open.error, 'Belge açılamadı. Lütfen tekrar deneyin.')}</Alert> : null}
      {query.isPending ? <Loading label="Belgeler yükleniyor" /> : null}
      {query.data && items.length === 0 ? (
        <Card>
          <EmptyText>{current.empty}</EmptyText>
        </Card>
      ) : null}
      {items.map((item) => {
        const name = `${item.studentFirstName} ${item.studentLastName}`
        return (
          <DocumentCard
            key={item.id}
            item={item}
            header={
              <Pressable accessibilityRole="button" accessibilityLabel={`Öğrenci: ${name}`} onPress={() => go(studentPath(item.studentId))} hitSlop={6}>
                <AppText weight="semibold" style={styles.student}>
                  {name} · {item.studentNumber}
                </AppText>
              </Pressable>
            }
            opening={open.isPending && open.variables?.id === item.id}
            onOpen={() => open.mutate(item)}
            actions={<ReviewActions item={item} />}
          />
        )
      })}
      <LoadMore shown={items.length} total={total} loading={query.isFetchingNextPage} onPress={() => void query.fetchNextPage()} />
    </Screen>
  )
}

const styles = StyleSheet.create({
  student: { fontSize: fontSizes.lg, color: colors.primary },
})
