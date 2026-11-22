import { useInfiniteQuery } from '@tanstack/react-query'
import { meetingNotesApi } from '../../api/meetingNotes'
import { Card, EmptyText, LoadMore } from '../../components/kit'
import { SharedNoteEntry } from '../../components/SharedNoteEntry'
import { Alert, Loading, Screen } from '../../components/ui'
import { errorText } from '../../hooks/mutations'
import { nextPageParam } from '../../lib/paging'

const PAGE_SIZE = 10

/** Kendisiyle paylaşılan notların tamamı (sayfalı). Öğrenciye özel uç noktadan gelir; takip ve uyarı bilgisi içermez (K-74). */
export default function SharedNotesScreen() {
  const query = useInfiniteQuery({
    queryKey: ['shared-notes'],
    queryFn: ({ pageParam }) => meetingNotesApi.listMine(pageParam, PAGE_SIZE),
    initialPageParam: 1,
    getNextPageParam: nextPageParam,
  })

  if (query.isPending) return <Loading label="Görüşme notları yükleniyor" />
  const notes = query.data?.pages.flatMap((p) => p.items) ?? []
  const total = query.data?.pages[0]?.totalCount ?? 0

  return (
    <Screen inTabs refreshing={query.isRefetching && !query.isFetchingNextPage} onRefresh={() => void query.refetch()}>
      {query.isError ? <Alert>{errorText(query.error, 'Görüşme notları yüklenemedi.')}</Alert> : null}
      <Card>
        {notes.length === 0 && !query.isError ? <EmptyText>Danışmanınızın sizinle paylaştığı bir görüşme notu yok.</EmptyText> : null}
        {notes.map((note, i) => (
          <SharedNoteEntry key={note.id} note={note} last={i === notes.length - 1} />
        ))}
      </Card>
      <LoadMore shown={notes.length} total={total} loading={query.isFetchingNextPage} onPress={() => void query.fetchNextPage()} />
    </Screen>
  )
}
