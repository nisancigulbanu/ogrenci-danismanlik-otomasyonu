import { Construction } from 'lucide-react'
import { useLocation } from 'react-router'
import { useAuth } from '../auth/useAuth'
import { PageHeader } from '../components/PageHeader'
import { navigationFor } from '../layout/navigation'
import styles from './PlaceholderPage.module.css'

/** Henüz yapılmamış menü sayfaları için yer tutucu; hangi adımda ekleneceğini gösterir. */
export function PlaceholderPage() {
  const { user } = useAuth()
  const { pathname } = useLocation()
  const item = user ? navigationFor(user.roles)?.items.find((i) => i.path === pathname) : undefined

  if (!item) {
    return <PageHeader title="Sayfa bulunamadı" description="Bu sayfa yok ya da erişim yetkiniz bulunmuyor." />
  }

  return (
    <>
      <PageHeader title={item.label} />
      <div className={styles.box}>
        <Construction size={28} aria-hidden="true" />
        <p>Bu ekran yakında eklenecek.</p>
        <p className={styles.step}>Yol haritası adımı: {item.plannedStep}</p>
      </div>
    </>
  )
}
