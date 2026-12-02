import { useState } from 'react'
import { StyleSheet, View } from 'react-native'
import { ApiError, NetworkError } from '../api/client'
import { useAuth } from '../auth/AuthContext'
import { Guard } from '../auth/Guard'
import { paths } from '../auth/paths'
import { Alert, AppText, Button, Screen, TextField } from '../components/ui'
import { DEMO_PASSWORD, demoAccounts, showDemoLogin, type DemoAccount } from '../lib/demoAccounts'
import { colors, fontSizes, radii, spacing } from '../theme'

/**
 * Giriş (tasarım "1 · Giriş.png"in mobil karşılığı). Kurumsal e-posta ve okul (OBİS) şifresiyle girilir;
 * şifreyi OBİS doğrular, uygulama saklamaz.
 */
export default function LoginScreen() {
  return (
    <Guard path={paths.login}>
      <LoginForm />
    </Guard>
  )
}

function LoginForm() {
  const { login } = useAuth()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [errors, setErrors] = useState<{ email?: string; password?: string }>({})
  const [serverError, setServerError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  async function submit() {
    const trimmed = email.trim()
    const next = {
      email: !trimmed ? 'Kurumsal e-posta adresinizi yazın.' : trimmed.includes('@') ? undefined : 'E-posta adresinizin tamamını yazın.',
      password: password ? undefined : 'Şifrenizi yazın.',
    }
    setErrors(next)
    setServerError(null)
    if (next.email || next.password) return
    await signIn(trimmed, password)
  }

  /** Hızlı giriş: demo hesabın bilgilerini alanlara yazar ve hemen giriş yapar. */
  async function quickLogin(account: DemoAccount) {
    setEmail(account.email)
    setPassword(DEMO_PASSWORD)
    setErrors({})
    setServerError(null)
    await signIn(account.email, DEMO_PASSWORD)
  }

  async function signIn(address: string, secret: string) {
    setBusy(true)
    try {
      await login({ email: address, password: secret, rememberMe: false })
      // Yönlendirmeyi Guard yapar (oturum değişince beklenen ekran değişir)
    } catch (error) {
      setServerError(
        error instanceof ApiError || error instanceof NetworkError ? error.message : 'Giriş yapılamadı. Lütfen tekrar deneyin.',
      )
      setBusy(false)
    }
  }

  return (
    <Screen>
      <View style={styles.brand}>
        <View style={styles.logo}>
          <AppText weight="semibold" style={styles.logoText}>
            ÖD
          </AppText>
        </View>
        <AppText weight="semibold" style={styles.title} accessibilityRole="header">
          Danışmanlık Sistemi
        </AppText>
        <AppText style={styles.subtitle}>Okul e-posta adresiniz ve OBİS şifrenizle giriş yapın.</AppText>
      </View>

      <View style={styles.card}>
        {serverError ? <Alert>{serverError}</Alert> : null}
        <TextField
          label="Kurumsal e-posta"
          value={email}
          onChangeText={setEmail}
          placeholder="ogrencino@ogr.selcuk.edu.tr"
          keyboardType="email-address"
          autoCapitalize="none"
          autoCorrect={false}
          autoComplete="email"
          textContentType="username"
          error={errors.email}
        />
        <TextField
          label="Şifre"
          value={password}
          onChangeText={setPassword}
          secureTextEntry
          revealable
          autoComplete="password"
          textContentType="password"
          onSubmitEditing={submit}
          error={errors.password}
        />
        <Button title="Giriş yap" onPress={submit} loading={busy} />
        <AppText style={styles.note}>
          Bu uygulama şifrenizi saklamaz. Şifrenizi unuttuysanız OBİS'in şifre yenileme adımlarını izleyin.
        </AppText>
      </View>

      {showDemoLogin ? (
        <View style={styles.demo}>
          <AppText weight="semibold" style={styles.demoTitle} accessibilityRole="header">
            Hızlı giriş (demo hesaplar)
          </AppText>
          {demoAccounts.map((account) => (
            <Button
              key={account.email}
              title={`${account.role} · ${account.name}`}
              accessibilityLabel={`${account.role} olarak giriş yap (${account.name})`}
              variant="secondary"
              small
              disabled={busy}
              onPress={() => void quickLogin(account)}
            />
          ))}
        </View>
      ) : null}
    </Screen>
  )
}

const styles = StyleSheet.create({
  brand: { alignItems: 'center', gap: spacing.sm, marginTop: spacing.xl },
  logo: {
    width: 56,
    height: 56,
    borderRadius: radii.lg,
    backgroundColor: colors.navy,
    alignItems: 'center',
    justifyContent: 'center',
  },
  logoText: { color: colors.textOnPrimary, fontSize: fontSizes.title },
  title: { fontSize: fontSizes.page, color: colors.text },
  subtitle: { fontSize: fontSizes.md, color: colors.textMuted, textAlign: 'center' },
  card: {
    backgroundColor: colors.surface,
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: radii.lg,
    padding: spacing.lg,
    gap: spacing.lg,
  },
  demo: {
    borderWidth: 1,
    borderStyle: 'dashed',
    borderColor: colors.border,
    borderRadius: radii.lg,
    padding: spacing.md,
    gap: spacing.sm,
  },
  demoTitle: { fontSize: fontSizes.sm, color: colors.textMuted },
  note: { fontSize: fontSizes.sm, color: colors.textMuted, textAlign: 'center' },
})
