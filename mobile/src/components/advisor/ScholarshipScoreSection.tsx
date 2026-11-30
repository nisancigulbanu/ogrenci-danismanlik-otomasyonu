import { useQuery } from '@tanstack/react-query'
import { StyleSheet, View } from 'react-native'
import { apiFetch } from '../../api/client'
import type { ScholarshipScore } from '../../api/types'
import { errorText } from '../../hooks/mutations'
import { colors, fontSizes, spacing } from '../../theme'
import { Badge, Card } from '../kit'
import { Alert, AppText, Loading } from '../ui'

/**
 * Burs (yemek bursu) puanı, kategori kategori döküm (5.7; web'deki ScholarshipScoreCard). Öğrencinin aktif danışmanı
 * görür; öğrenci kendi puanını görmez. Ayarlar yalnızca web'de (bölüm başkanı).
 */
export function ScholarshipScoreSection({ studentId }: { studentId: number }) {
  const query = useQuery({
    queryKey: ['scholarship-score', studentId],
    queryFn: () => apiFetch<ScholarshipScore>(`/api/students/${studentId}/scholarship-score`),
  })
  return (
    <Card title="Burs puanı">
      {query.isPending ? <Loading label="Burs puanı yükleniyor" /> : null}
      {query.isError ? <Alert>{errorText(query.error, 'Burs puanı yüklenemedi.')}</Alert> : null}
      {query.data ? <ScoreView score={query.data} /> : null}
    </Card>
  )
}

function ScoreView({ score }: { score: ScholarshipScore }) {
  return (
    <View style={styles.container} testID="scholarship-score">
      {score.total !== null ? (
        <AppText style={styles.total} accessibilityLabel={`Toplam puan ${score.total} / 100`}>
          <AppText weight="semibold" style={styles.totalNumber}>
            {score.total}
          </AppText>{' '}
          / 100
        </AppText>
      ) : null}
      <View style={styles.badges}>
        {score.needsMealScholarship === true ? <Badge tone="info">Yemek bursu ihtiyacı var</Badge> : null}
        {score.needsMealScholarship === false ? <Badge tone="neutral">{`Eşiğin (${score.threshold}) altında`}</Badge> : null}
        {score.priorityGroups.map((g) => (
          <Badge key={g} tone="success">{`Öncelikli: ${g}`}</Badge>
        ))}
        {score.warnings.map((w) => (
          <Badge key={w} tone="warning">
            {w}
          </Badge>
        ))}
      </View>
      {score.reason ? <AppText style={styles.muted}>{score.reason}</AppText> : null}
      {score.categories.map((c) => (
        <View key={c.code} style={styles.row}>
          <View style={styles.rowHeader}>
            <AppText weight="semibold" style={styles.flex}>{`${c.code}. ${c.title}`}</AppText>
            <AppText weight="semibold">{`${c.points ?? '—'} / ${c.max}`}</AppText>
          </View>
          <AppText style={styles.muted}>{c.detail}</AppText>
        </View>
      ))}
      {score.priorityBonus > 0 ? (
        <View style={styles.rowHeader}>
          <AppText weight="semibold" style={styles.flex}>
            Öncelikli grup ek puanı
          </AppText>
          <AppText weight="semibold">{`+${score.priorityBonus}`}</AppText>
        </View>
      ) : null}
    </View>
  )
}

const styles = StyleSheet.create({
  container: { gap: spacing.sm },
  total: { fontSize: fontSizes.lg, color: colors.textSecondary },
  totalNumber: { fontSize: fontSizes.page, color: colors.text },
  badges: { flexDirection: 'row', flexWrap: 'wrap', gap: spacing.sm },
  row: { gap: 2, paddingVertical: spacing.xs, borderTopWidth: 1, borderTopColor: colors.divider },
  rowHeader: { flexDirection: 'row', alignItems: 'center', gap: spacing.sm },
  flex: { flex: 1 },
  muted: { fontSize: fontSizes.sm, color: colors.textMuted },
})
