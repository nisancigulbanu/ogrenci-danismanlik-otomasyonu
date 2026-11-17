import { useQuery } from '@tanstack/react-query'
import { Bell, LogOut, Menu, X } from 'lucide-react'
import { useState } from 'react'
import { NavLink, Outlet, useNavigate } from 'react-router'
import { termsApi } from '../api/students'
import { useAuth } from '../auth/useAuth'
import { Avatar } from '../components/Avatar'
import { Logo } from '../components/Logo'
import { navigationFor, roleLabels } from './navigation'
import styles from './AppShell.module.css'

/** Giriş yapmış kullanıcının uygulama kabuğu: solda role göre menü, üstte bar, ortada sayfa içeriği. */
export function AppShell() {
  const { user, logout } = useAuth()
  const navigate = useNavigate()
  const [menuOpen, setMenuOpen] = useState(false)
  const currentTerm = useQuery({ queryKey: ['current-term'], queryFn: termsApi.current, staleTime: 60 * 60 * 1000 })

  const navigation = user ? navigationFor(user.roles) : null
  if (!user || !navigation) {
    return null
  }

  const handleLogout = async () => {
    await logout()
    navigate('/giris', { replace: true })
  }

  return (
    <div className={styles.shell}>
      <aside className={`${styles.sidebar} ${menuOpen ? styles.sidebarOpen : ''}`} aria-label="Ana menü">
        <div className={styles.sidebarHeader}>
          <Logo title="Danışmanlık Sistemi" subtitle={roleLabels[navigation.role]} />
          <button type="button" className={styles.closeButton} onClick={() => setMenuOpen(false)} aria-label="Menüyü kapat">
            <X size={20} />
          </button>
        </div>

        <nav className={styles.nav}>
          {navigation.items.map(({ path, label, icon: Icon }) => (
            <NavLink
              key={path}
              to={path}
              onClick={() => setMenuOpen(false)}
              className={({ isActive }) => `${styles.navLink} ${isActive ? styles.navLinkActive : ''}`}
            >
              <Icon size={20} aria-hidden="true" />
              <span>{label}</span>
            </NavLink>
          ))}
        </nav>

        <div className={styles.userBox}>
          <div className={styles.userInfo}>
            <Avatar name={user.displayName} tone="dark" />
            <div>
              <div className={styles.userName}>{user.displayName}</div>
              <div className={styles.userRole}>{roleLabels[navigation.role]}</div>
            </div>
          </div>
          <button type="button" className={styles.logoutButton} onClick={handleLogout}>
            <LogOut size={18} aria-hidden="true" />
            Çıkış yap
          </button>
        </div>
      </aside>

      {menuOpen ? <div className={styles.backdrop} onClick={() => setMenuOpen(false)} aria-hidden="true" /> : null}

      <div className={styles.main}>
        <header className={styles.topbar}>
          <button type="button" className={styles.menuButton} onClick={() => setMenuOpen(true)} aria-label="Menüyü aç">
            <Menu size={22} />
          </button>
          <div className={styles.topbarActions}>
            {currentTerm.data ? (
              <span className={styles.termBadge} title="Güncel dönem">
                {currentTerm.data.label}
              </span>
            ) : null}
            {/* Bildirimler 3.3'te eklenecek */}
            <button type="button" className={styles.iconButton} aria-label="Bildirimler" disabled title="Bildirimler yakında">
              <Bell size={20} />
            </button>
          </div>
        </header>
        <main className={styles.content}>
          <Outlet />
        </main>
      </div>
    </div>
  )
}
