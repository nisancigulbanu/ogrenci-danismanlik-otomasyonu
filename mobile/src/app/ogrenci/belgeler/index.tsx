import { useInfiniteQuery, useMutation } from '@tanstack/react-query'
import { router, useLocalSearchParams } from 'expo-router'
import { useState } from 'react'
import { StyleSheet, View } from 'react-native'
import { documentsApi, openDocument } from '../../../api/documents'
import type { DocumentItem } from '../../../api/types'
import { paths } from '../../../auth/paths'
import { Badge, Card, Dialog, DialogActions, EmptyText, LoadMore } from '../../../components/kit'
import { Alert, AppText, Button, Loading, Screen } from '../../../components/ui'
import { errorText, useDocumentMutation } from '../../../hooks/mutations'
import { useRefreshOnFocus } from '../../../hooks/useRefreshOnFocus'
import { documentBadge, documentTypeLabels, fileKindLabel, formatFileSize } from '../../../lib/documents'
import { formatLocalDate } from '../../../lib/format'
import { nextPageParam } from '../../../lib/paging'
import { colors, fontSizes, radii, spacing } from '../../../theme'

const PAGE_SIZE = 10

/**
 * Belgelerim (tasarım 14, rapor Senaryo 4): yüklenen belgeler, durumları ve danışman notları. "Düzeltilmiş sürümü
 * yükle" ve "Geri çek" düğmelerini sunucunun bayrakları (canReplace, canDelete) belirler. "Aç" dosyayı indirip
 * telefonun görüntüleyicisiyle açar.
 */
export default function StudentDocuments() {
  const { gonderildi } = useLocalSearchParams<{ gonderildi?: string }>()
  const [deleting, setDeleting] = useState<DocumentItem | null>(null)
  const query = useInfiniteQuery({
    queryKey: ['documents', 'All'],
    queryFn: ({ pageParam }) => documentsApi.list('All', pageParam, PAGE_SIZE),
    initialPageParam: 1,
    getNextPageParam: nextPageParam,
  })
  const open = useMutation({ mutationFn: openDocument })
  useRefreshOnFocus(query.refetch)

  if (query.isPending) return <Loading label="Belgeler yükleniyor" />
  const items = query.data?.pages.flatMap((p) => p.items) ?? []
  const first = query.data?.pages[0]

  return (
    <Screen inTabs refreshing={query.isRefetching && !query.isFetchingNextPage} onRefresh={() => void query.refetch()}>
      {query.isError ? <Alert>{errorText(query.error, 'Belgeler yüklenemedi.')}</Alert> : null}
      {first ? (
        <>
          <Button title="Yeni belge yükle" onPress={() => router.push(paths.studentUpload)} disabled={!first.canUpload} />
          {!first.canUpload ? (
            <Alert variant="info">
              İncelenmeyi bekleyen en fazla {first.maxPending} belgeniz olabilir. Danışmanınızın incelemesini bekleyin veya bekleyen bir
              belgeyi geri çekin.
            </Alert>
          ) : null}
        </>
      ) : null}
      {gonderildi === '1' ? <Alert variant="info">Belgeniz danışmanınıza iletildi. Durumunu bu listeden izleyebilirsiniz.</Alert> : null}
      {open.isError ? <Alert>{errorText(open.error, 'Belge açılamadı. Lütfen tekrar deneyin.')}</Alert> : null}

      {items.length === 0 && !query.isError ? (
        <Card>
          <EmptyText>Henüz belge yüklemediniz.</EmptyText>
        </Card>
      ) : null}
      {items.map((item) => (
        <DocumentCard
          key={item.id}
          item={item}
          opening={open.isPending && open.variables?.id === item.id}
          onOpen={() => open.mutate(item)}
          onDelete={() => setDeleting(item)}
        />
      ))}
      <LoadMore shown={items.length} total={first?.totalCount ?? 0} loading={query.isFetchingNextPage} onPress={() => void query.fetchNextPage()} />

      {deleting ? <DeleteDialog item={deleting} onClose={() => setDeleting(null)} /> : null}
    </Screen>
  )
}

function DocumentCard({ item, opening, onOpen, onDelete }: { item: DocumentItem; opening: boolean; onOpen: () => void; onDelete: () => void }) {
  const badge = documentBadge(item)
  return (
    <Card>
      <View style={styles.top}>
        <View style={styles.kind} importantForAccessibility="no-hide-descendants" accessibilityElementsHidden>
          <AppText weight="semibold" style={styles.kindText}>
            {fileKindLabel(item.fileName)}
          </AppText>
        </View>
        <View style={styles.flex}>
          <AppText weight="semibold" numberOfLines={2}>
            {item.fileName}
          </AppText>
          <AppText style={styles.muted}>
            {documentTypeLabels[item.type]} · {formatFileSize(item.sizeBytes)} · {formatLocalDate(item.uploadedAt)}
          </AppText>
        </View>
      </View>
      {item.description ? <AppText style={styles.secondary}>{item.description}</AppText> : null}
      <Badge tone={badge.tone}>{badge.label}</Badge>
      {item.replacesFileName ? <AppText style={styles.muted}>Düzeltilmiş sürüm: "{item.replacesFileName}" yerine</AppText> : null}
      {item.reviewNote ? <AppText style={styles.secondary}>Danışman notu: {item.reviewNote}</AppText> : null}
      <View style={styles.actions}>
        {item.canReplace ? (
          <Button
            title="Düzeltilmiş sürümü yükle"
            small
            accessibilityLabel={`Düzeltilmiş sürümü yükle: ${item.fileName}`}
            onPress={() =>
              router.push({
                pathname: paths.studentUpload,
                params: { yerine: String(item.id), tur: item.type, ad: item.fileName, not: item.reviewNote ?? '' },
              })
            }
          />
        ) : null}
        <Button title="Aç" small variant="secondary" accessibilityLabel={`Aç: ${item.fileName}`} loading={opening} onPress={onOpen} />
        {item.canDelete ? (
          <Button title="Geri çek" small variant="secondary" accessibilityLabel={`Geri çek: ${item.fileName}`} onPress={onDelete} />
        ) : null}
      </View>
    </Card>
  )
}

function DeleteDialog({ item, onClose }: { item: DocumentItem; onClose: () => void }) {
  const mutation = useDocumentMutation(() => documentsApi.remove(item.id), onClose)
  return (
    <Dialog title="Belgeyi geri çek" onClose={onClose}>
      {mutation.isError ? <Alert>{errorText(mutation.error, 'Belge geri çekilemedi.')}</Alert> : null}
      <AppText style={styles.secondary}>"{item.fileName}" danışmanınız incelemeden geri çekilecek ve dosya silinecek.</AppText>
      <DialogActions confirmLabel="Geri çek" onCancel={onClose} onConfirm={() => mutation.mutate(undefined)} loading={mutation.isPending} />
    </Dialog>
  )
}

const styles = StyleSheet.create({
  flex: { flex: 1 },
  top: { flexDirection: 'row', gap: spacing.md, alignItems: 'center' },
  kind: {
    width: 44,
    height: 44,
    borderRadius: radii.md,
    backgroundColor: colors.primarySoft,
    alignItems: 'center',
    justifyContent: 'center',
  },
  kindText: { fontSize: fontSizes.xs, color: colors.primary },
  muted: { fontSize: fontSizes.sm, color: colors.textMuted },
  secondary: { fontSize: fontSizes.md, color: colors.textSecondary },
  actions: { flexDirection: 'row', flexWrap: 'wrap', gap: spacing.sm },
})
