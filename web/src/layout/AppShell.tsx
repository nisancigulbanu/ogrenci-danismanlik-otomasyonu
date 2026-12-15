import { useQuery, useQueryClient } from '@tanstack/react-query'
import { ArrowLeftRight, LogOut, Menu, ShieldCheck, X } from 'lucide-react'
import { useState } from 'react'
import { NavLink, Outlet, useNavigate } from 'react-router'
import { termsApi } from '../api/students'
import type { Role } from '../api/types'
import { homePathFor } from '../auth/paths'
import { useAuth } from '../auth/useAuth'
import { Avatar } from '../components/Avatar'
import { Logo } from '../components/Logo'
import { AppointmentAcknowledgementGate } from '../pages/appointments/AppointmentAcknowledgementGate'
import { navigationFor, roleLabels, type NavItem } from './navigation'
import { ThemeToggle } from '../components/ThemeToggle'
import { NotificationMenu } from './NotificationMenu'
import { useNotificationSummary } from './useNotificationSummary'
import styles from './AppShell.module.css'

/** Giriş yapmış kullanıcının uygulama kabuğu: solda role göre menü, üstte bar, ortada sayfa içeriği. */
export function AppShell() {
  const { user, logout, switchRole } = useAuth()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [menuOpen, setMenuOpen] = useState(false)
  const [switching, setSwitching] = useState(false)
  const currentTerm = useQuery({ queryKey: ['current-term'], queryFn: termsApi.current, staleTime: 60 * 60 * 1000 })
  const summary = useNotificationSummary()

  const navigation = user ? navigationFor(user.roles) : null
  if (!user || !navigation) {
    return null
  }

  const handleLogout = async () => {
    await logout()
    navigate('/giris', { replace: true })
  }

  // Bölüm başkanı: danışman ↔ bölüm başkanı görünümü. Önbellek temizlenir (görünümler farklı veri görür).
  const otherRoles = (user.availableRoles as Role[]).filter((role) => role !== navigation.role)
  const handleSwitch = async (role: Role) => {
    setSwitching(true)
    try {
      const switched = await switchRole(role)
      queryClient.clear()
      setMenuOpen(false)
      navigate(homePathFor(switched), { replace: true })
    } finally {
      setSwitching(false)
    }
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
          {navigation.items.map(({ path, label, icon: Icon, badge }) => {
            const count = badgeValue(badge, summary.data)
            return (
              <NavLink
                key={path}
                to={path}
                onClick={() => setMenuOpen(false)}
                className={({ isActive }) => `${styles.navLink} ${isActive ? styles.navLinkActive : ''}`}
              >
                <Icon size={20} aria-hidden="true" />
                <span>{label}</span>
                {count > 0 ? (
                  <span className={styles.navBadge}>
                    {count}
                    <span className="visually-hidden"> bekleyen</span>
                  </span>
                ) : null}
              </NavLink>
            )
          })}
        </nav>

        <div className={styles.userBox}>
          <div className={styles.userInfo}>
            <Avatar name={user.displayName} tone="dark" />
            <div>
              <div className={styles.userName}>{user.displayName}</div>
              <div className={styles.userRole}>{roleLabels[navigation.role]}</div>
            </div>
          </div>
          {otherRoles.map((role) => (
            <button
              key={role}
              type="button"
              className={styles.logoutButton}
              onClick={() => void handleSwitch(role)}
              disabled={switching}
            >
              <ArrowLeftRight size={18} aria-hidden="true" />
              {roleLabels[role]} görünümüne geç
            </button>
          ))}
          <NavLink to="/kvkk-ve-gizlilik" className={styles.logoutButton}>
            <ShieldCheck size={18} aria-hidden="true" />
            KVKK ve gizlilik
          </NavLink>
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
            <ThemeToggle />
            <NotificationMenu />
          </div>
        </header>
        <main className={styles.content}>
          <Outlet />
        </main>
        {/* Öğrenci: danışman randevuyu onaylayınca / saatini değiştirince kapatılamayan bilgilendirme (madde 3) */}
        {navigation.role === 'Student' ? <AppointmentAcknowledgementGate /> : null}
      </div>
    </div>
  )
}

/** Menü rozetindeki sayı: danışmanın bekleyen randevu talepleri / incelenecek belgeleri. */
function badgeValue(
  badge: NavItem['badge'],
  summary: { pendingAppointmentCount: number; pendingDocumentCount: number } | undefined,
): number {
  if (!summary || !badge) return 0
  return badge === 'appointments' ? summary.pendingAppointmentCount : summary.pendingDocumentCount
}
