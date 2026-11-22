import type { ReactNode } from 'react'
import { useState } from 'react'
import { StyleSheet, View } from 'react-native'
import { documentsApi } from '../api/documents'
import type { DocumentItem } from '../api/types'
import { useDocumentMutation } from '../hooks/mutations'
import { documentBadge, documentTypeLabels, fileKindLabel, formatFileSize } from '../lib/documents'
import { formatLocalDate } from '../lib/format'
import { colors, fontSizes, radii, spacing } from '../theme'
import { Badge, Card } from './kit'
import { NoteActionDialog } from './NoteActionDialog'
import { AppText, Button } from './ui'

/**
 * Belge kartı (öğrencinin Belgelerim ekranı ve danışmanın belge listeleri). header: danışmanda öğrenci adı;
 * actions: role göre düğmeler. "Aç" her zaman vardır (yetki kontrolü sunucuda).
 */
export function DocumentCard({
  item,
  header,
  opening,
  onOpen,
  actions,
}: {
  item: DocumentItem
  header?: ReactNode
  opening: boolean
  onOpen: () => void
  actions?: ReactNode
}) {
  const badge = documentBadge(item)
  return (
    <Card>
      {header}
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
        {actions}
        <Button title="Aç" small variant="secondary" accessibilityLabel={`Aç: ${item.fileName}`} loading={opening} onPress={onOpen} />
      </View>
    </Card>
  )
}

/**
 * Danışmanın inceleme düğmeleri (yalnızca sunucu canReview dediğinde): "İncelendi" ve notlu "Düzeltme iste"
 * (web'deki ReviewButtons + CorrectionDialog). Not zorunludur: öğrenci neyi düzelteceğini bilmeli.
 */
export function ReviewActions({ item }: { item: DocumentItem }) {
  const [correcting, setCorrecting] = useState(false)
  const reviewed = useDocumentMutation(() => documentsApi.review(item.id, 'Reviewed', null))
  const correction = useDocumentMutation(
    (note: string) => documentsApi.review(item.id, 'CorrectionRequested', note),
    () => setCorrecting(false),
  )
  if (!item.canReview) return null
  return (
    <>
      <Button
        title="İncelendi"
        small
        accessibilityLabel={`İncelendi: ${item.fileName}`}
        loading={reviewed.isPending}
        onPress={() => reviewed.mutate(undefined)}
      />
      <Button title="Düzeltme iste" small variant="secondary" accessibilityLabel={`Düzeltme iste: ${item.fileName}`} onPress={() => setCorrecting(true)} />
      {reviewed.isError ? <AppText style={styles.error}>İşaretlenemedi. Lütfen tekrar deneyin.</AppText> : null}
      {correcting ? (
        <NoteActionDialog
          title="Düzeltme iste"
          description={`"${item.fileName}" için öğrenciden düzeltilmiş sürüm istenecek.`}
          confirmLabel="Düzeltme iste"
          noteLabel="Öğrenciye açıklama"
          noteRequired
          requiredMessage="Öğrenciye neyin düzeltileceğini yazın."
          pending={correction.isPending}
          error={correction.error}
          onConfirm={(note) => correction.mutate(note ?? '')}
          onClose={() => setCorrecting(false)}
        />
      ) : null}
    </>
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
  error: { color: colors.warning, fontSize: fontSizes.sm, width: '100%' },
})
