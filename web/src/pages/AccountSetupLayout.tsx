import type { ReactNode } from 'react'
import { useNavigate } from 'react-router'
import { useAuth } from '../auth/useAuth'
import { Logo } from '../components/Logo'
import styles from './AccountSetupLayout.module.css'

/** Şifre değiştirme ve KVKK onayı ekranlarının ortak çerçevesi: üstte adım göstergesi, ortada kart. */
export function AccountSetupLayout({ step, title, children }: { step: 1 | 2; title: string; children: ReactNode }) {
  const { user, logout } = useAuth()
  const navigate = useNavigate()
  // Şifre değişikliği gerekmiyorsa yalnızca KVKK adımı vardır
  const totalSteps = user?.mustChangePassword || step === 1 ? 2 : 1
  const currentStep = totalSteps === 1 ? 1 : step

  const handleLogout = async () => {
    await logout()
    navigate('/giris', { replace: true })
  }

  return (
    <div className={styles.page}>
      <header className={styles.header}>
        <Logo title="Öğrenci Danışmanlık Sistemi" />
        <button type="button" className={styles.logout} onClick={handleLogout}>
          Çıkış yap
        </button>
      </header>
      <main className={styles.main}>
        <div className={styles.card}>
          <p className={styles.step}>
            Hesap kurulumu · Adım {currentStep} / {totalSteps}
          </p>
          <h1 className={styles.title}>{title}</h1>
          {children}
        </div>
      </main>
    </div>
  )
}
