import { ArrowLeft, LogOut } from 'lucide-react-native'
import { Pressable, StyleSheet } from 'react-native'
import { useAuth } from '../auth/AuthContext'
import { colors, fontSizes, fonts, spacing } from '../theme'
import { AppText } from './ui'

/** Üst başlığın ortak görünümü (sekmeler ve sekme içi Stack ekranları aynı başlığı kullanır). */
export const headerStyleOptions = {
  headerStyle: { backgroundColor: colors.navy },
  headerTintColor: colors.textOnPrimary,
  headerTitleStyle: { fontFamily: fonts.semibold, fontSize: fontSizes.title },
} as const

/** Başlıktaki "Çıkış" düğmesi (kök ekranlarda). */
export function LogoutButton() {
  const { logout } = useAuth()
  return (
    <Pressable accessibilityRole="button" accessibilityLabel="Çıkış yap" onPress={() => void logout()} style={styles.button} hitSlop={8}>
      <LogOut size={18} color={colors.textOnPrimary} />
      <AppText weight="medium" style={styles.text}>
        Çıkış
      </AppText>
    </Pressable>
  )
}

/** Başlıktaki geri oku (sekme çubuğunda görünmeyen ekranlar için). */
export function BackButton({ onPress }: { onPress: () => void }) {
  return (
    <Pressable accessibilityRole="button" accessibilityLabel="Geri" onPress={onPress} style={styles.back} hitSlop={8}>
      <ArrowLeft size={22} color={colors.textOnPrimary} />
    </Pressable>
  )
}

const styles = StyleSheet.create({
  button: { flexDirection: 'row', alignItems: 'center', gap: spacing.xs, paddingHorizontal: spacing.lg },
  text: { color: colors.textOnPrimary, fontSize: fontSizes.md },
  back: { paddingHorizontal: spacing.lg, minHeight: 44, justifyContent: 'center' },
})
