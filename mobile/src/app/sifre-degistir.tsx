import { useState } from 'react'
import { authApi } from '../api/auth'
import { ApiError, NetworkError } from '../api/client'
import { Guard } from '../auth/Guard'
import { passwordRuleError } from '../auth/passwordRules'
import { paths } from '../auth/paths'
import { AccountSetup } from '../components/AccountSetup'
import { Alert, AppText, Button, TextField } from '../components/ui'
import { colors } from '../theme'

/**
 * Zorunlu şifre değiştirme (yönetici şifreyi sıfırladıktan sonraki ilk giriş). Başarılı olunca sunucu yeni token döner;
 * yeni refresh token güvenli depoya yazılır, yönlendirmeyi Guard yapar (sıradaki adım KVKK veya ana ekran).
 */
export default function ChangePasswordScreen() {
  return (
    <Guard path={paths.changePassword}>
      <ChangePasswordForm />
    </Guard>
  )
}

function ChangePasswordForm() {
  const [currentPassword, setCurrentPassword] = useState('')
  const [newPassword, setNewPassword] = useState('')
  const [repeatPassword, setRepeatPassword] = useState('')
  const [errors, setErrors] = useState<{ newPassword?: string; repeatPassword?: string }>({})
  const [serverError, setServerError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  async function submit() {
    const next = {
      newPassword: passwordRuleError(newPassword),
      repeatPassword: newPassword !== repeatPassword ? 'Şifreler birbiriyle aynı değil.' : undefined,
    }
    setErrors(next)
    if (next.newPassword || next.repeatPassword) return

    setServerError(null)
    setBusy(true)
    try {
      await authApi.changePassword(currentPassword, newPassword)
    } catch (error) {
      setServerError(
        error instanceof ApiError || error instanceof NetworkError ? error.message : 'Şifre değiştirilemedi. Lütfen tekrar deneyin.',
      )
      setBusy(false)
    }
  }

  return (
    <AccountSetup step={1} title="Yeni şifrenizi belirleyin">
      <AppText style={{ color: colors.textSecondary }}>
        Hesabınızın şifresi sıfırlandı. Devam etmek için size verilen geçici şifreyi yeni bir şifreyle değiştirin.
      </AppText>
      {serverError ? <Alert>{serverError}</Alert> : null}
      <TextField label="Geçici şifre" value={currentPassword} onChangeText={setCurrentPassword} secureTextEntry autoComplete="current-password" />
      <TextField
        label="Yeni şifre"
        value={newPassword}
        onChangeText={setNewPassword}
        secureTextEntry
        autoComplete="new-password"
        placeholder="En az 8 karakter; büyük, küçük harf ve rakam"
        error={errors.newPassword}
      />
      <TextField
        label="Yeni şifre (tekrar)"
        value={repeatPassword}
        onChangeText={setRepeatPassword}
        secureTextEntry
        autoComplete="new-password"
        error={errors.repeatPassword}
      />
      <Button title="Şifremi değiştir" onPress={submit} loading={busy} />
    </AccountSetup>
  )
}
