import { useInfiniteQuery, useMutation, useQuery } from '@tanstack/react-query'
import { useLocalSearchParams } from 'expo-router'
import { useState } from 'react'
import { Pressable, StyleSheet } from 'react-native'
import { documentCategoriesApi, documentsApi, openDocument, type DocumentListFilter } from '../../api/documents'
import type { DocumentView } from '../../api/types'
import { DocumentCard, ReviewActions } from '../../components/DocumentCard'
import { Card, ChipGroup, EmptyText, LoadMore } from '../../components/kit'
import { Alert, AppText, Button, Loading, Screen } from '../../components/ui'
import { errorText } from '../../hooks/mutations'
import { useRefreshOnFocus } from '../../hooks/useRefreshOnFocus'
import { paths } from '../../auth/paths'
import { studentPath } from '../../lib/advisorNav'
import { nextPageParam } from '../../lib/paging'
import { colors, fontSizes } from '../../theme'
import { go } from '../../lib/nav'

const PAGE_SIZE = 10

const views: { value: Exclude<DocumentView, 'All'>; label: string; empty: string }[] = [
  { value: 'Pending', label: 'İncelenecek', empty: 'İncelenmeyi bekleyen belge yok.' },
  { value: 'Reviewed', label: 'İncelenmiş', empty: 'Bu dönem incelenmiş belge yok.' },
]

/**
 * Danışmanın belgeleri (web'deki AdvisorDocumentsPage; sekme çubuğunda yok, ana sayfadan ve "belge yüklendi"
 * bildiriminden açılır, K-94). Yalnızca aktif öğrencilerin bu dönemki belgeleri (geçmiş dönemden kalan bekleyenler
 * dahil; arşiv web'de); kategoriye göre süzülür (8.6). İnceleme düğmelerini sunucu (canReview) belirler.
 */
export default function AdvisorDocuments() {
  const { kategori } = useLocalSearchParams<{ kategori?: string }>()
  const [view, setView] = useState<Exclude<DocumentView, 'All'>>('Pending')
  const [category, setCategory] = useState(kategori ?? 'all')
  // Kategoriler ekranından "Belgeleri göster" ile gelinince süzgeç o kategoriye geçer (ekran açık kalsa da);
  // parametre değişimi render sırasında yakalanır (efektle ikinci çizim yapılmaz)
  const [lastParam, setLastParam] = useState(kategori)
  if (kategori !== lastParam) {
    setLastParam(kategori)
    if (kategori) setCategory(kategori)
  }
  const categories = useQuery({ queryKey: ['document-categories'], queryFn: documentCategoriesApi.list })
  const filter: DocumentListFilter =
    category === 'Other' ? { scope: 'Current', type: 'Other' } : category !== 'all' ? { scope: 'Current', categoryId: Number(category) } : { scope: 'Current' }
  const current = views.find((v) => v.value === view) ?? views[0]
  const query = useInfiniteQuery({
    queryKey: ['documents', view, 'current', category],
    queryFn: ({ pageParam }) => documentsApi.list(view, pageParam, PAGE_SIZE, undefined, filter),
    initialPageParam: 1,
    getNextPageParam: nextPageParam,
  })
  useRefreshOnFocus(query.refetch)
  const open = useMutation({ mutationFn: openDocument })
  const items = query.data?.pages.flatMap((p) => p.items) ?? []
  const total = query.data?.pages[0]?.totalCount ?? 0

  return (
    <Screen inTabs refreshing={query.isRefetching && !query.isFetchingNextPage} onRefresh={() => void query.refetch()}>
      <Button title="Belge kategorileri" variant="secondary" onPress={() => go(paths.advisorCategories)} />
      <ChipGroup label="Görünüm" options={views.map(({ value, label }) => ({ value, label }))} value={view} onChange={setView} />
      {categories.data && categories.data.length > 0 ? (
        <ChipGroup
          label="Kategori"
          options={[
            { value: 'all', label: 'Tümü' },
            ...categories.data.map((c) => ({ value: String(c.id), label: c.name })),
            { value: 'Other', label: 'Diğer' },
          ]}
          value={category}
          onChange={setCategory}
        />
      ) : null}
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
