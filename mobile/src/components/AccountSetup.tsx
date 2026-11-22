import type { ReactNode } from 'react'
import { StyleSheet, View } from 'react-native'
import { useAuth } from '../auth/AuthContext'
import { colors, fontSizes, radii, spacing } from '../theme'
import { AppText, Button, Screen } from './ui'

/** Hesap kurulumu ekranlarının ortak düzeni: adım göstergesi (1/2 şifre, 2/2 KVKK), başlık ve çıkış. */
export function AccountSetup({ step, title, children }: { step: 1 | 2; title: string; children: ReactNode }) {
  const { logout } = useAuth()
  return (
    <Screen>
      <View style={styles.header}>
        <AppText style={styles.step}>Hesap kurulumu · Adım {step}/2</AppText>
        <AppText weight="semibold" style={styles.title} accessibilityRole="header">
          {title}
        </AppText>
      </View>
      <View style={styles.card}>{children}</View>
      <Button title="Çıkış yap" variant="secondary" onPress={() => void logout()} />
    </Screen>
  )
}

const styles = StyleSheet.create({
  header: { gap: spacing.xs, marginTop: spacing.lg },
  step: { fontSize: fontSizes.sm, color: colors.textMuted },
  title: { fontSize: fontSizes.page },
  card: {
    backgroundColor: colors.surface,
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: radii.lg,
    padding: spacing.lg,
    gap: spacing.lg,
  },
})
