import { StyleSheet, View } from 'react-native'
import { useAuth } from '../auth/AuthContext'
import { colors, fontSizes, radii, spacing } from '../theme'
import { AppText, Screen } from './ui'

/** Henüz yapılmamış sekme: hangi yol haritası adımında ekleneceğini söyler (web'deki yer tutucu sayfanın karşılığı). */
export function PlaceholderScreen({ title, step }: { title: string; step: string }) {
  const { user } = useAuth()
  return (
    <Screen inTabs>
      <View style={styles.card}>
        <AppText style={styles.greeting}>Merhaba, {user?.displayName}</AppText>
        <AppText weight="semibold" style={styles.title} accessibilityRole="header">
          {title}
        </AppText>
        <AppText style={styles.body}>Bu ekran {step} adımında eklenecek.</AppText>
      </View>
    </Screen>
  )
}

const styles = StyleSheet.create({
  card: {
    backgroundColor: colors.surface,
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: radii.lg,
    padding: spacing.lg,
    gap: spacing.sm,
  },
  greeting: { fontSize: fontSizes.md, color: colors.textMuted },
  title: { fontSize: fontSizes.title },
  body: { fontSize: fontSizes.md, color: colors.textSecondary },
})
