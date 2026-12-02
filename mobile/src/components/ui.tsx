import { AlertTriangle, Eye, EyeOff, Info } from 'lucide-react-native'
import { useState, type ReactNode } from 'react'
import {
  ActivityIndicator,
  KeyboardAvoidingView,
  Platform,
  Pressable,
  RefreshControl,
  ScrollView,
  StyleSheet,
  Text,
  TextInput,
  View,
  type TextInputProps,
  type TextProps,
} from 'react-native'
import { SafeAreaView } from 'react-native-safe-area-context'
import { colors, controlHeight, fontSizes, fonts, radii, spacing } from '../theme'

/** Uygulama metni: IBM Plex Sans ve tema rengiyle. */
export function AppText({ style, weight = 'regular', ...props }: TextProps & { weight?: keyof typeof fonts }) {
  return <Text {...props} style={[styles.text, { fontFamily: fonts[weight] }, style]} />
}

/**
 * Ekran zemini: güvenli alan + kaydırma; klavye açılınca alanlar görünür kalır.
 * inTabs: sekmeli kabuk içinde üst başlık ve alt sekme çubuğu güvenli alanı zaten karşılar.
 */
export function Screen({
  children,
  scroll = true,
  inTabs = false,
  refreshing,
  onRefresh,
}: {
  children: ReactNode
  scroll?: boolean
  inTabs?: boolean
  /** Aşağı çekip yenileme (listeler): onRefresh verilirse etkin olur. */
  refreshing?: boolean
  onRefresh?: () => void
}) {
  const content = scroll ? (
    <ScrollView
      contentContainerStyle={styles.scrollContent}
      keyboardShouldPersistTaps="handled"
      refreshControl={
        onRefresh ? <RefreshControl refreshing={refreshing ?? false} onRefresh={onRefresh} colors={[colors.primary]} /> : undefined
      }
    >
      {children}
    </ScrollView>
  ) : (
    <View style={styles.scrollContent}>{children}</View>
  )
  return (
    <SafeAreaView style={styles.screen} edges={inTabs ? ['left', 'right'] : ['top', 'bottom', 'left', 'right']}>
      <KeyboardAvoidingView style={styles.flex} behavior={Platform.OS === 'ios' ? 'padding' : undefined}>
        {content}
      </KeyboardAvoidingView>
    </SafeAreaView>
  )
}

export function Button({
  title,
  onPress,
  loading = false,
  disabled = false,
  variant = 'primary',
  accessibilityHint,
  accessibilityLabel,
  small = false,
}: {
  title: string
  onPress: () => void
  loading?: boolean
  disabled?: boolean
  variant?: 'primary' | 'secondary'
  accessibilityHint?: string
  /** Aynı metinli birden çok düğme varsa ekran okuyucu için ayırt edici ad (ör. "Aç: rapor.pdf") */
  accessibilityLabel?: string
  /** Kart içi küçük düğme (yine en az 44 pt dokunma alanı) */
  small?: boolean
}) {
  const inactive = disabled || loading
  const primary = variant === 'primary'
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityState={{ disabled: inactive, busy: loading }}
      accessibilityHint={accessibilityHint}
      accessibilityLabel={accessibilityLabel}
      disabled={inactive}
      onPress={onPress}
      style={({ pressed }) => [
        styles.button,
        small && styles.buttonSmall,
        primary ? styles.buttonPrimary : styles.buttonSecondary,
        pressed && primary && styles.buttonPrimaryPressed,
        inactive && styles.buttonInactive,
      ]}
    >
      {loading ? (
        <ActivityIndicator color={primary ? colors.textOnPrimary : colors.primary} />
      ) : (
        <AppText
          weight="semibold"
          style={[primary ? styles.buttonTextPrimary : styles.buttonTextSecondary, small && styles.buttonTextSmall]}
        >
          {title}
        </AppText>
      )}
    </Pressable>
  )
}

/** Etiketli metin alanı; hata metni alanın altında, ekran okuyucuya da okunur. */
/** revealable: şifre alanında "Şifreyi göster" düğmesi (secureTextEntry ile birlikte kullanılır). */
export function TextField({
  label,
  error,
  revealable,
  secureTextEntry,
  ...props
}: TextInputProps & { label: string; error?: string; revealable?: boolean }) {
  const [revealed, setRevealed] = useState(false)
  const input = (
    <TextInput
      accessibilityLabel={label}
      placeholderTextColor={colors.textMuted}
      style={[styles.input, revealable ? styles.inputWithButton : null, error ? styles.inputError : null]}
      secureTextEntry={secureTextEntry && !(revealable && revealed)}
      {...props}
    />
  )
  return (
    <View style={styles.field}>
      <AppText weight="medium" style={styles.label}>
        {label}
      </AppText>
      {revealable ? (
        <View style={styles.inputWrap}>
          {input}
          <Pressable
            accessibilityRole="button"
            accessibilityLabel="Şifreyi göster"
            accessibilityState={{ selected: revealed }}
            hitSlop={4}
            onPress={() => setRevealed((v) => !v)}
            style={styles.revealButton}
          >
            {revealed ? <EyeOff size={20} color={colors.textMuted} /> : <Eye size={20} color={colors.textMuted} />}
          </Pressable>
        </View>
      ) : (
        input
      )}
      {error ? <AppText style={styles.fieldError}>{error}</AppText> : null}
    </View>
  )
}

/** Uyarı kutusu: turuncu = hata/dikkat (kırmızı kullanılmaz), mavi = bilgi. */
export function Alert({ variant = 'warning', children }: { variant?: 'warning' | 'info'; children: ReactNode }) {
  const warning = variant === 'warning'
  const Icon = warning ? AlertTriangle : Info
  return (
    <View
      accessibilityRole={warning ? 'alert' : 'summary'}
      style={[styles.alert, warning ? styles.alertWarning : styles.alertInfo]}
    >
      <Icon size={18} color={warning ? colors.warning : colors.primary} />
      <AppText style={[styles.alertText, { color: warning ? colors.warning : colors.textSecondary }]}>{children}</AppText>
    </View>
  )
}

export function Loading({ label }: { label: string }) {
  return (
    <View style={styles.center} accessibilityLabel={label} accessibilityRole="progressbar">
      <ActivityIndicator size="large" color={colors.primary} />
    </View>
  )
}

const styles = StyleSheet.create({
  flex: { flex: 1 },
  text: { color: colors.text, fontSize: fontSizes.md },
  screen: { flex: 1, backgroundColor: colors.bgPage },
  scrollContent: { flexGrow: 1, padding: spacing.lg, gap: spacing.lg },
  center: { flex: 1, alignItems: 'center', justifyContent: 'center', backgroundColor: colors.bgPage },
  button: {
    minHeight: controlHeight,
    borderRadius: radii.md,
    alignItems: 'center',
    justifyContent: 'center',
    paddingHorizontal: spacing.lg,
  },
  buttonSmall: { minHeight: 44, paddingHorizontal: spacing.md },
  buttonTextSmall: { fontSize: fontSizes.md },
  buttonPrimary: { backgroundColor: colors.primary },
  buttonPrimaryPressed: { backgroundColor: colors.primaryPressed },
  buttonSecondary: { backgroundColor: colors.surface, borderWidth: 1, borderColor: colors.borderInput },
  buttonInactive: { opacity: 0.55 },
  buttonTextPrimary: { color: colors.textOnPrimary, fontSize: fontSizes.lg },
  buttonTextSecondary: { color: colors.text, fontSize: fontSizes.lg },
  field: { gap: spacing.xs },
  label: { fontSize: fontSizes.md, color: colors.textSecondary },
  input: {
    minHeight: controlHeight,
    borderWidth: 1,
    borderColor: colors.borderInput,
    borderRadius: radii.md,
    backgroundColor: colors.surface,
    paddingHorizontal: spacing.md,
    fontSize: fontSizes.lg,
    fontFamily: fonts.regular,
    color: colors.text,
  },
  inputWrap: { justifyContent: 'center' },
  inputWithButton: { paddingRight: controlHeight },
  revealButton: {
    position: 'absolute',
    right: 0,
    width: controlHeight,
    height: controlHeight,
    alignItems: 'center',
    justifyContent: 'center',
  },
  inputError: { borderColor: colors.warning },
  fieldError: { color: colors.warning, fontSize: fontSizes.sm },
  alert: {
    flexDirection: 'row',
    gap: spacing.sm,
    padding: spacing.md,
    borderRadius: radii.md,
    borderWidth: 1,
    alignItems: 'flex-start',
  },
  alertWarning: { backgroundColor: colors.warningSoft, borderColor: colors.warningSoft },
  alertInfo: { backgroundColor: colors.primarySoft, borderColor: colors.primarySoft },
  alertText: { flex: 1, fontSize: fontSizes.md },
})
