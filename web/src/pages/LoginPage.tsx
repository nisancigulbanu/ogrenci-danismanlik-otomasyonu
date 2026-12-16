import { Check } from 'lucide-react'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { Link, Navigate, useLocation, useNavigate } from 'react-router'
import { ApiError } from '../api/client'
import { devObisSourceApi, type ObisSourceInfo } from '../api/devObisSource'
import { landingPathFor } from '../auth/paths'
import { useAuth } from '../auth/useAuth'
import { Alert } from '../components/Alert'
import { Button } from '../components/Button'
import { Checkbox } from '../components/Checkbox'
import { Logo } from '../components/Logo'
import { TextField } from '../components/TextField'
import { ThemeToggle } from '../components/ThemeToggle'
import { demoAccountsFor, showDemoLogin, type DemoAccount } from '../lib/demoAccounts'
import styles from './LoginPage.module.css'

/**
 * Hesap türü sekmesi (Salı revizyonu, madde 6): seçime göre e-postanın uzantısı sabitlenir; kullanıcı yalnızca öğrenci
 * numarasını ya da kullanıcı adını yazar. Tam adres yazılır/yapıştırılırsa olduğu gibi kullanılır ve sekme alan adına
 * göre kendiliğinden seçilir. Rolü yine OBİS belirler; sekme yalnızca yazımı kolaylaştırır.
 */
type AccountType = 'student' | 'staff'
const accountTypes: Record<AccountType, { label: string; domain: string; placeholder: string }> = {
  student: { label: 'Öğrenci', domain: 'ogr.selcuk.edu.tr', placeholder: 'Öğrenci numaranız (ör. 220201034)' },
  staff: { label: 'Akademisyen', domain: 'selcuk.edu.tr', placeholder: 'Kullanıcı adınız (ör. akaya)' },
}
const ACCOUNT_TYPE_KEY = 'giris-hesap-turu'

function accountTypeOf(email: string): AccountType | null {
  const domain = email.split('@')[1]?.trim().toLowerCase()
  return domain === accountTypes.student.domain ? 'student' : domain === accountTypes.staff.domain ? 'staff' : null
}

function savedAccountType(): AccountType {
  try {
    return localStorage.getItem(ACCOUNT_TYPE_KEY) === 'staff' ? 'staff' : 'student'
  } catch {
    return 'student'
  }
}

/**
 * Giriş ekranı (tasarım: "1 · Giriş.png"). Kurumsal e-posta ve okul (OBİS) şifresiyle girilir; şifreyi OBİS doğrular,
 * uygulama saklamaz. Rol, OBİS'ten gelen kayda göre otomatik belirlenir.
 */
export function LoginPage() {
  const { status, user, login } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  // Rıza geri alındıktan sonra gelen bilgi mesajı (9.3)
  const redirectNotice = (location.state as { notice?: string } | null)?.notice

  const [accountType, setAccountType] = useState<AccountType>(savedAccountType)
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [rememberMe, setRememberMe] = useState(false)
  const [fieldErrors, setFieldErrors] = useState<{ email?: string; password?: string }>({})
  const [error, setError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)
  const [showForgotInfo, setShowForgotInfo] = useState(false)

  // Geliştirmede OBİS kaynağı seçicisi (7.2): sahte OBİS / okul test servisi. Uç yoksa (404) seçici gösterilmez.
  const queryClient = useQueryClient()
  const sourceQuery = useQuery({
    queryKey: ['dev-obis-source'],
    queryFn: devObisSourceApi.get,
    enabled: showDemoLogin,
    retry: false,
    staleTime: Infinity,
  })
  const source = sourceQuery.data
  const [switchingTo, setSwitchingTo] = useState<string | null>(null)
  const [sourceError, setSourceError] = useState<string | null>(null)
  const demoAccounts = demoAccountsFor(source?.current)

  // Zaten giriş yapılmışsa doğru sayfaya geç
  if (status === 'authenticated' && user) {
    return <Navigate to={landingPathFor(user)} replace />
  }

  const chooseAccountType = (type: AccountType) => {
    setAccountType(type)
    setFieldErrors((current) => ({ ...current, email: undefined }))
    try {
      localStorage.setItem(ACCOUNT_TYPE_KEY, type)
    } catch {
      // Tarayıcı depolamayı kapatmışsa yalnızca hatırlanmaz
    }
  }

  // Tam adres yazılırsa uzantı gizlenir; alan adı tanınıyorsa sekme kendiliğinden seçilir
  const changeEmail = (value: string) => {
    setEmail(value)
    const detected = accountTypeOf(value)
    if (detected && detected !== accountType) chooseAccountType(detected)
  }
  const typedFullAddress = email.includes('@')

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault()
    const trimmed = email.trim()
    const errors = {
      email: !trimmed
        ? 'Kurumsal e-posta adresinizi girin.'
        : /\s/.test(trimmed)
          ? 'E-posta adresinde boşluk olamaz.'
          : trimmed.endsWith('@')
            ? 'E-posta adresinizin tamamını girin.'
            : undefined,
      password: password ? undefined : 'Şifrenizi girin.',
    }
    setFieldErrors(errors)
    if (errors.email || errors.password) {
      return
    }
    await signIn(typedFullAddress ? trimmed : `${trimmed}@${accountTypes[accountType].domain}`, password)
  }

  /** Hızlı giriş: seçili kaynaktaki demo hesabın bilgilerini alanlara yazar ve hemen giriş yapar. */
  const quickLogin = async (account: DemoAccount) => {
    changeEmail(account.email)
    setPassword(account.password)
    setFieldErrors({})
    await signIn(account.email, account.password)
  }

  /** OBİS kaynağını değiştirir; sunucu o kaynağın veritabanına geçer (boşsa senkronizasyon çalışır). */
  const selectSource = async (key: string) => {
    if (!source || key === source.current || switchingTo) {
      return
    }
    setSwitchingTo(key)
    setSourceError(null)
    setError(null)
    setEmail('')
    setPassword('')
    try {
      const updated = await devObisSourceApi.select(key)
      queryClient.setQueryData<ObisSourceInfo>(['dev-obis-source'], updated)
    } catch (err) {
      setSourceError(err instanceof ApiError ? err.message : 'Kaynak değiştirilemedi: sunucuya ulaşılamadı.')
    } finally {
      setSwitchingTo(null)
    }
  }

  const sourceStatusText = (info: ObisSourceInfo) =>
    info.ready ? `${info.students} aktif öğrenci yüklü.` : (info.message ?? 'Bu kaynağın verisi henüz yüklenmedi.')

  const signIn = async (trimmed: string, secret: string) => {
    setError(null)
    setSubmitting(true)
    try {
      const loggedIn = await login({ email: trimmed, password: secret, rememberMe })
      // Giriş öncesi açılmak istenen sayfaya dön (hesap kurulumu tamamsa)
      const from = (location.state as { from?: string } | null)?.from
      const landing = landingPathFor(loggedIn)
      const goingToApp = !loggedIn.kvkkConsentRequired
      navigate(goingToApp && from ? from : landing, { replace: true })
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Sunucuya ulaşılamadı. İnternet bağlantınızı kontrol edin.')
      setSubmitting(false)
    }
  }

  return (
    <div className={styles.page}>
      <section className={styles.intro} aria-label="Sistem hakkında">
        <Logo size="large" title="Öğrenci Danışmanlık Sistemi" subtitle="Bilgisayar Mühendisliği Bölümü" />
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
        <div className={styles.themeToggle}>
          <ThemeToggle />
        </div>
        <form className={styles.form} onSubmit={handleSubmit} noValidate>
          <h1 className={styles.title}>Giriş yap</h1>
          <p className={styles.subtitle}>
            Okul e-posta adresiniz ve OBİS şifrenizle giriş yapın. Rolünüz OBİS'teki kaydınıza göre belirlenir.
          </p>

          <div className={styles.accountTabs} role="tablist" aria-label="Hesap türü">
            {(Object.keys(accountTypes) as AccountType[]).map((type) => (
              <button
                key={type}
                type="button"
                role="tab"
                aria-selected={accountType === type}
                className={styles.accountTab}
                onClick={() => chooseAccountType(type)}
              >
                {accountTypes[type].label}
              </button>
            ))}
          </div>

          {redirectNotice && !error ? <Alert variant="info">{redirectNotice}</Alert> : null}
          {error ? <Alert>{error}</Alert> : null}

          <TextField
            label="Kurumsal e-posta"
            type="text"
            inputMode="email"
            autoCapitalize="none"
            spellCheck={false}
            placeholder={accountTypes[accountType].placeholder}
            autoComplete="username"
            value={email}
            onChange={(e) => changeEmail(e.target.value)}
            suffix={typedFullAddress ? '' : `@${accountTypes[accountType].domain}`}
            error={fieldErrors.email}
          />
          <TextField
            label="Şifre"
            type="password"
            revealable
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
              Bu sistem şifrenizi saklamaz; giriş okulun öğrenci bilgi sistemi (OBİS) şifrenizle yapılır. Şifrenizi OBİS'in
              şifre yenileme adımlarıyla değiştirebilirsiniz.
            </Alert>
          ) : null}

          <Button type="submit" fullWidth loading={submitting}>
            Giriş yap
          </Button>
          <p className={styles.kvkkLink}>
            Giriş yaparak kişisel verilerinizin <Link to="/kvkk-ve-gizlilik">KVKK aydınlatma metni</Link> kapsamında
            işlendiğini bilirsiniz; ilk girişte onayınız ayrıca istenir.
          </p>

          {showDemoLogin ? (
            <section className={styles.demo} aria-labelledby="demo-login-title">
              <h2 id="demo-login-title" className={styles.demoTitle}>
                Hızlı giriş (demo hesaplar)
              </h2>
              {source ? (
                <>
                  <div className={styles.sourceRow}>
                    <span id="obis-source-label" className={styles.sourceLabel}>
                      OBİS kaynağı
                    </span>
                    <div className={styles.sourceToggle} role="radiogroup" aria-labelledby="obis-source-label">
                      {source.options.map((option) => (
                        <button
                          key={option.key}
                          type="button"
                          role="radio"
                          aria-checked={option.key === source.current}
                          title={option.baseUrl}
                          className={styles.sourceOption}
                          disabled={submitting || switchingTo !== null}
                          onClick={() => void selectSource(option.key)}
                        >
                          {option.label}
                        </button>
                      ))}
                    </div>
                  </div>
                  <p className={styles.sourceStatus} role="status">
                    {switchingTo
                      ? 'Kaynak değiştiriliyor; veri ilk kez yükleniyorsa birkaç saniye sürebilir…'
                      : sourceStatusText(source)}
                  </p>
                  {sourceError ? <Alert>{sourceError}</Alert> : null}
                </>
              ) : null}
              <div className={styles.demoButtons}>
                {demoAccounts.map((account) => (
                  <button
                    key={account.email}
                    type="button"
                    className={styles.demoButton}
                    disabled={submitting || switchingTo !== null}
                    aria-label={`${account.role} olarak giriş yap (${account.name})`}
                    onClick={() => void quickLogin(account)}
                  >
                    <span className={styles.demoRole}>{account.role}</span>
                    <span className={styles.demoName}>{account.name}</span>
                  </button>
                ))}
              </div>
            </section>
          ) : null}
        </form>
      </section>
    </div>
  )
}
