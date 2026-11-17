import { Check, Lock } from 'lucide-react'
import { useState, type FormEvent } from 'react'
import { Navigate, useLocation, useNavigate } from 'react-router'
import { ApiError } from '../api/client'
import { landingPathFor } from '../auth/paths'
import { useAuth } from '../auth/useAuth'
import { Alert } from '../components/Alert'
import { Button } from '../components/Button'
import { Checkbox } from '../components/Checkbox'
import { Logo } from '../components/Logo'
import { TextField } from '../components/TextField'
import styles from './LoginPage.module.css'

/** Giriş ekranı (tasarım: "1 · Giriş.png"). Rol, hesaba göre otomatik belirlenir. */
export function LoginPage() {
  const { status, user, login } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()

  const [userName, setUserName] = useState('')
  const [password, setPassword] = useState('')
  const [rememberMe, setRememberMe] = useState(false)
  const [fieldErrors, setFieldErrors] = useState<{ userName?: string; password?: string }>({})
  const [error, setError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)
  const [showForgotInfo, setShowForgotInfo] = useState(false)

  // Zaten giriş yapılmışsa doğru sayfaya geç
  if (status === 'authenticated' && user) {
    return <Navigate to={landingPathFor(user)} replace />
  }

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault()
    const errors = {
      userName: userName.trim() ? undefined : 'Öğrenci no veya kullanıcı adınızı girin.',
      password: password ? undefined : 'Şifrenizi girin.',
    }
    setFieldErrors(errors)
    if (errors.userName || errors.password) {
      return
    }

    setError(null)
    setSubmitting(true)
    try {
      const loggedIn = await login({ userName: userName.trim(), password, rememberMe })
      // Giriş öncesi açılmak istenen sayfaya dön (hesap kurulumu tamamsa)
      const from = (location.state as { from?: string } | null)?.from
      const landing = landingPathFor(loggedIn)
      const goingToApp = !loggedIn.mustChangePassword && !loggedIn.kvkkConsentRequired
      navigate(goingToApp && from ? from : landing, { replace: true })
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Sunucuya ulaşılamadı. İnternet bağlantınızı kontrol edin.')
      setSubmitting(false)
    }
  }

  return (
    <div className={styles.page}>
      <section className={styles.intro} aria-label="Sistem hakkında">
        <Logo title="Öğrenci Danışmanlık Sistemi" subtitle="Bilgisayar Mühendisliği Bölümü" />
        <div className={styles.introText}>
          <h2 className={styles.headline}>Danışmanlık görüşmeleri, randevular ve belgeler tek yerde.</h2>
          <p className={styles.lead}>
            Danışmanlar öğrencilerinin akademik durumunu izler ve görüşmelerini kaydeder. Öğrenciler randevu alır ve belge
            yükler.
          </p>
        </div>
        <ul className={styles.assurances}>
          <li>
            <Check size={18} aria-hidden="true" /> Akademik bilgiler Öğrenci Bilgi Sistemi'nden okunur
          </li>
          <li>
            <Check size={18} aria-hidden="true" /> Her danışman yalnızca kendi öğrencilerini görür
          </li>
          <li>
            <Check size={18} aria-hidden="true" /> Tüm erişimler KVKK kapsamında kayıt altına alınır
          </li>
        </ul>
      </section>

      <section className={styles.formSide}>
        <form className={styles.form} onSubmit={handleSubmit} noValidate>
          <h1 className={styles.title}>Giriş yap</h1>
          <p className={styles.subtitle}>Rolünüz (danışman, öğrenci, yönetici) hesabınıza göre otomatik belirlenir.</p>

          {error ? <Alert>{error}</Alert> : null}

          <TextField
            label="Öğrenci no veya kullanıcı adı"
            placeholder="ör. 220201034"
            autoComplete="username"
            value={userName}
            onChange={(e) => setUserName(e.target.value)}
            error={fieldErrors.userName}
          />
          <TextField
            label="Şifre"
            type="password"
            autoComplete="current-password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            error={fieldErrors.password}
          />

          <div className={styles.row}>
            <Checkbox label="Beni hatırla" checked={rememberMe} onChange={(e) => setRememberMe(e.target.checked)} />
            <button type="button" className={styles.linkButton} onClick={() => setShowForgotInfo((v) => !v)}>
              Şifremi unuttum
            </button>
          </div>
          {showForgotInfo ? (
            <Alert variant="info">
              Şifrenizi bölüm sekreterliği sıfırlayabilir. Size verilecek geçici şifreyle giriş yaptıktan sonra yeni şifrenizi
              belirlersiniz.
            </Alert>
          ) : null}

          <Button type="submit" fullWidth loading={submitting}>
            Giriş yap
          </Button>

          <div className={styles.divider}>
            <span>veya</span>
          </div>
          <button type="button" className={styles.ssoButton} disabled>
            <Lock size={18} aria-hidden="true" /> Okul hesabıyla giriş
          </button>
          <p className={styles.ssoNote}>Bilgi işlem entegrasyonu tamamlanınca etkinleşecek</p>
        </form>
      </section>
    </div>
  )
}
