import { StyleSheet, View } from 'react-native'
import type { SharedNote } from '../api/types'
import { appointmentTopicLabel, formatDate, meetingTypeLabels } from '../lib/format'
import { colors, fontSizes, spacing } from '../theme'
import { Badge } from './kit'
import { AppText } from './ui'

/** Paylaşılan bir görüşme notu: tarih, tür, konu, özet, karar ve sonraki adım, yazan danışman (web'deki SharedNoteEntry). */
export function SharedNoteEntry({ note, last = false }: { note: SharedNote; last?: boolean }) {
  return (
    <View style={[styles.entry, !last && styles.divider]}>
      <View style={styles.meta}>
        <AppText weight="semibold" style={styles.date}>
          {formatDate(note.meetingDate)}
        </AppText>
        <AppText style={styles.muted}>· {meetingTypeLabels[note.meetingType]}</AppText>
        <Badge tone="info">{appointmentTopicLabel(note)}</Badge>
      </View>
      <AppText style={styles.summary}>{note.summary}</AppText>
      {note.decision ? (
        <AppText style={styles.detail}>
          <AppText weight="semibold" style={styles.detail}>
            Alınan karar:{' '}
          </AppText>
          {note.decision}
        </AppText>
      ) : null}
      {note.nextStep ? (
        <AppText style={styles.detail}>
          <AppText weight="semibold" style={styles.detail}>
            Sonraki adım:{' '}
          </AppText>
          {note.nextStep}
        </AppText>
      ) : null}
      <AppText style={styles.muted}>{note.advisorName}</AppText>
    </View>
  )
}

const styles = StyleSheet.create({
  entry: { gap: spacing.xs, paddingBottom: spacing.md },
  divider: { borderBottomWidth: 1, borderBottomColor: colors.divider },
  meta: { flexDirection: 'row', alignItems: 'center', flexWrap: 'wrap', gap: spacing.sm },
  date: { fontSize: fontSizes.md },
  summary: { fontSize: fontSizes.md, color: colors.text, lineHeight: 21 },
  detail: { fontSize: fontSizes.md, color: colors.textSecondary, lineHeight: 21 },
  muted: { fontSize: fontSizes.sm, color: colors.textMuted },
})
