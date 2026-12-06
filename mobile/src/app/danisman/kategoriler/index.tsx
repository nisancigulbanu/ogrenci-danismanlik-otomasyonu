import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { StyleSheet, View } from 'react-native'
import { documentCategoriesApi } from '../../../api/documents'
import type { DocumentCategoryItem } from '../../../api/types'
import { paths } from '../../../auth/paths'
import { Badge, Card, Dialog, DialogActions, EmptyText } from '../../../components/kit'
import { Alert, AppText, Button, Loading, Screen } from '../../../components/ui'
import { errorText, useCategoryMutation } from '../../../hooks/mutations'
import { useRefreshOnFocus } from '../../../hooks/useRefreshOnFocus'
import { categoryDateRange, categoryStateBadge, submissionBadge } from '../../../lib/documents'
import { formatLocalDate } from '../../../lib/format'
import { go } from '../../../lib/nav'
import { colors, fontSizes, spacing } from '../../../theme'

/**
 * Danışmanın belge kategorileri (8.6; web'deki "Belge kategorilerim" kartı). Kategori açılır, düzenlenir, kapatılır,
 * belgesi yoksa silinir; "Kim yükledi" seçilen öğrencilerin durumunu gösterir. Düğmeleri sunucunun can* bayrakları belirler.
 */
export default function AdvisorCategories() {
  const query = useQuery({ queryKey: ['document-categories'], queryFn: documentCategoriesApi.list })
  useRefreshOnFocus(query.refetch)
  const [expanded, setExpanded] = useState<number | null>(null)
  const [closing, setClosing] = useState<DocumentCategoryItem | null>(null)
  const [deleting, setDeleting] = useState<DocumentCategoryItem | null>(null)

  return (
    <Screen inTabs refreshing={query.isRefetching} onRefresh={() => void query.refetch()}>
      <Button title="Yeni kategori" onPress={() => go(paths.advisorCategoryForm)} />
      <AppText style={styles.muted}>
        İstediğiniz belge için kategori açın; seçtiğiniz öğrenciler belgeyi açık olduğu tarihler arasında yükler ve bildirim alır.
      </AppText>
      {query.isError ? <Alert>{errorText(query.error, 'Kategoriler yüklenemedi.')}</Alert> : null}
      {query.isPending ? <Loading label="Kategoriler yükleniyor" /> : null}
      {query.data && query.data.length === 0 ? (
        <Card>
          <EmptyText>Henüz kategori açmadınız.</EmptyText>
        </Card>
      ) : null}
      {query.data?.map((category) => {
        const badge = categoryStateBadge(category.state)
        const isOpen = expanded === category.id
        return (
          <Card key={category.id}>
            <View style={styles.titleRow}>
              <AppText weight="semibold" style={styles.name}>
                {category.name}
              </AppText>
              <Badge tone={badge.tone}>{badge.label}</Badge>
            </View>
            <AppText style={styles.muted}>
              {categoryDateRange(category.opensOn, category.closesOn)} · {category.submittedCount}/{category.studentCount} öğrenci yükledi
              {category.pendingCount > 0 ? ` · ${category.pendingCount} belge incelenmeyi bekliyor` : ''}
            </AppText>
            <View style={styles.actions}>
              <Button
                title={isOpen ? 'Gizle' : 'Kim yükledi'}
                small
                variant="secondary"
                accessibilityLabel={`${category.name}: ${isOpen ? 'öğrencileri gizle' : 'kim yükledi'}`}
                onPress={() => setExpanded(isOpen ? null : category.id)}
              />
              {category.documentCount > 0 ? (
                <Button
                  title="Belgeleri göster"
                  small
                  variant="secondary"
                  accessibilityLabel={`${category.name}: belgeleri göster`}
                  onPress={() => go({ pathname: paths.advisorDocuments, params: { kategori: String(category.id) } })}
                />
              ) : null}
              {category.canEdit ? (
                <Button
                  title="Düzenle"
                  small
                  variant="secondary"
                  accessibilityLabel={`${category.name}: düzenle`}
                  onPress={() => go({ pathname: paths.advisorCategoryForm, params: { id: String(category.id) } })}
                />
              ) : null}
              {category.canClose ? (
                <Button title="Kapat" small variant="secondary" accessibilityLabel={`${category.name}: kapat`} onPress={() => setClosing(category)} />
              ) : null}
              {category.canDelete ? (
                <Button title="Sil" small variant="secondary" accessibilityLabel={`${category.name}: sil`} onPress={() => setDeleting(category)} />
              ) : null}
            </View>
            {isOpen ? <CategoryStudents id={category.id} /> : null}
          </Card>
        )
      })}
      {closing ? <CloseDialog category={closing} onClose={() => setClosing(null)} /> : null}
      {deleting ? <DeleteDialog category={deleting} onClose={() => setDeleting(null)} /> : null}
    </Screen>
  )
}

/** Seçilen öğrenciler ve durumları; yüklemeyenler önce. */
function CategoryStudents({ id }: { id: number }) {
  const query = useQuery({ queryKey: ['document-categories', id], queryFn: () => documentCategoriesApi.get(id) })
  if (query.isError) return <Alert>{errorText(query.error, 'Öğrenciler yüklenemedi.')}</Alert>
  if (query.isPending) return <Loading label="Öğrenciler yükleniyor" />
  return (
    <View style={styles.students}>
      {query.data.students.map((s) => {
        const badge = submissionBadge(s.status)
        return (
          <View key={s.studentId} style={styles.studentRow}>
            <View style={styles.flex}>
              <AppText weight="medium">
                {s.firstName} {s.lastName}
              </AppText>
              <AppText style={styles.muted}>
                {s.studentNumber} · {s.classYear}. sınıf
                {s.lastUploadedAt ? ` · ${formatLocalDate(s.lastUploadedAt)}` : ''}
                {s.isActiveAdvisee ? '' : ' · artık danışmanınız değil'}
              </AppText>
            </View>
            <Badge tone={badge.tone}>{badge.label}</Badge>
          </View>
        )
      })}
    </View>
  )
}

function CloseDialog({ category, onClose }: { category: DocumentCategoryItem; onClose: () => void }) {
  const mutation = useCategoryMutation(() => documentCategoriesApi.close(category.id), onClose)
  return (
    <Dialog title="Kategoriyi kapat" onClose={onClose}>
      {mutation.isError ? <Alert>{errorText(mutation.error, 'Kategori kapatılamadı.')}</Alert> : null}
      <AppText style={styles.secondary}>
        "{category.name}" son günden önce kapatılacak; öğrenciler artık yeni belge yükleyemez. Düzeltme istediğiniz belgelerin
        düzeltilmiş sürümü yine gönderilebilir.
      </AppText>
      <DialogActions confirmLabel="Kategoriyi kapat" onCancel={onClose} onConfirm={() => mutation.mutate(undefined)} loading={mutation.isPending} />
    </Dialog>
  )
}

function DeleteDialog({ category, onClose }: { category: DocumentCategoryItem; onClose: () => void }) {
  const mutation = useCategoryMutation(() => documentCategoriesApi.remove(category.id), onClose)
  return (
    <Dialog title="Kategoriyi sil" onClose={onClose}>
      {mutation.isError ? <Alert>{errorText(mutation.error, 'Kategori silinemedi.')}</Alert> : null}
      <AppText style={styles.secondary}>"{category.name}" silinecek. Bu kategoriye henüz belge yüklenmedi.</AppText>
      <DialogActions confirmLabel="Sil" onCancel={onClose} onConfirm={() => mutation.mutate(undefined)} loading={mutation.isPending} />
    </Dialog>
  )
}

const styles = StyleSheet.create({
  flex: { flex: 1 },
  muted: { fontSize: fontSizes.sm, color: colors.textMuted },
  secondary: { fontSize: fontSizes.md, color: colors.textSecondary },
  titleRow: { flexDirection: 'row', alignItems: 'center', gap: spacing.sm, flexWrap: 'wrap' },
  name: { fontSize: fontSizes.lg, color: colors.text },
  actions: { flexDirection: 'row', flexWrap: 'wrap', gap: spacing.sm },
  students: { gap: spacing.sm, paddingTop: spacing.sm, borderTopWidth: 1, borderTopColor: colors.border },
  studentRow: { flexDirection: 'row', alignItems: 'center', gap: spacing.sm },
})
