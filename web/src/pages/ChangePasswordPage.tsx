import { useState, type FormEvent } from 'react'
import { authApi } from '../api/auth'
import { passwordRuleError } from '../auth/passwordRules'
import { ApiError } from '../api/client'
import { Alert } from '../components/Alert'
import { Button } from '../components/Button'
import { TextField } from '../components/TextField'
import { AccountSetupLayout } from './AccountSetupLayout'
import styles from './ChangePasswordPage.module.css'

/**
 * Zorunlu şifre değiştirme (yönetici şifreyi sıfırladıktan sonraki ilk giriş).
 * Başarılı olunca oturum yenilenir; yönlendirmeyi RequireAuth yapar (sıradaki adım KVKK onayı veya uygulama).
 */
export function ChangePasswordPage() {
  const [currentPassword, setCurrentPassword] = useState('')
  const [newPassword, setNewPassword] = useState('')
  const [repeatPassword, setRepeatPassword] = useState('')
  const [errors, setErrors] = useState<{ newPassword?: string; repeatPassword?: string }>({})
  const [serverError, setServerError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault()
    const nextErrors = {
      newPassword: passwordRuleError(newPassword),
      repeatPassword: newPassword !== repeatPassword ? 'Şifreler birbiriyle aynı değil.' : undefined,
    }
    setErrors(nextErrors)
    if (nextErrors.newPassword || nextErrors.repeatPassword) {
      return
    }

    setServerError(null)
    setSubmitting(true)
    try {
      await authApi.changePassword(currentPassword, newPassword)
    } catch (err) {
      setServerError(err instanceof ApiError ? err.message : 'Şifre değiştirilemedi. Lütfen tekrar deneyin.')
      setSubmitting(false)
    }
  }

  return (
    <AccountSetupLayout step={1} title="Yeni şifrenizi belirleyin">
      <p>Hesabınızın şifresi sıfırlandı. Devam etmek için size verilen geçici şifreyi yeni bir şifreyle değiştirin.</p>
      <form className={styles.form} onSubmit={handleSubmit} noValidate>
        {serverError ? <Alert>{serverError}</Alert> : null}
        <TextField
          label="Geçici şifre"
          type="password"
          autoComplete="current-password"
          value={currentPassword}
          onChange={(e) => setCurrentPassword(e.target.value)}
        />
        <TextField
          label="Yeni şifre"
          type="password"
          autoComplete="new-password"
          hint="En az 8 karakter; büyük harf, küçük harf ve rakam içermeli."
          value={newPassword}
          onChange={(e) => setNewPassword(e.target.value)}
          error={errors.newPassword}
        />
        <TextField
          label="Yeni şifre (tekrar)"
          type="password"
          autoComplete="new-password"
          value={repeatPassword}
          onChange={(e) => setRepeatPassword(e.target.value)}
          error={errors.repeatPassword}
        />
        <Button type="submit" loading={submitting}>
          Şifremi değiştir
        </Button>
      </form>
    </AccountSetupLayout>
  )
}
