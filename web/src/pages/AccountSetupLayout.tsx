import type { ReactNode } from 'react'
import { useNavigate } from 'react-router'
import { useAuth } from '../auth/useAuth'
import { Logo } from '../components/Logo'
import { ThemeToggle } from '../components/ThemeToggle'
import styles from './AccountSetupLayout.module.css'

/** Hesap kurulumu (ilk girişte KVKK onayı) ekranının çerçevesi: üstte başlık ve çıkış, ortada kart. */
export function AccountSetupLayout({ title, children }: { title: string; children: ReactNode }) {
  const { logout } = useAuth()
  const navigate = useNavigate()

  const handleLogout = async () => {
    await logout()
    navigate('/giris', { replace: true })
  }

  return (
    <div className={styles.page}>
      <header className={styles.header}>
        <Logo title="Öğrenci Danışmanlık Sistemi" />
        <div className={styles.headerActions}>
          <ThemeToggle onDark />
          <button type="button" className={styles.logout} onClick={handleLogout}>
            Çıkış yap
          </button>
        </div>
      </header>
      <main className={styles.main}>
        <div className={styles.card}>
          <p className={styles.step}>Hesap kurulumu</p>
          <h1 className={styles.title}>{title}</h1>
          {children}
        </div>
      </main>
    </div>
  )
}
