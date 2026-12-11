import { Bell, Calendar, House, Users } from 'lucide-react-native'
import { useAuth } from '../../auth/AuthContext'
import { areaFor, paths } from '../../auth/paths'
import { RoleTabs } from '../../components/RoleTabs'
import { useNotificationSummary } from '../../hooks/notifications'
import { badgeCount } from '../../lib/notifications'

const badge = (count: number | undefined) => (count && count > 0 ? badgeCount(count) : undefined)

/**
 * Danışman sekmeleri (rapor Bölüm 12 mobil: ana sayfa, öğrenci detayı, randevu yönetimi, bildirimler). Randevular
 * sekmesinde bekleyen talep sayısı, Bildirimler'de okunmamış sayısı gösterilir. Belgeler sekme çubuğunda değildir;
 * ana sayfadaki karttan ve "belge yüklendi" bildiriminden açılır (K-94).
 */
export default function AdvisorLayout() {
  const { user } = useAuth()
  const summary = useNotificationSummary(user !== null && areaFor(user) === 'advisor')
  return (
    <RoleTabs
      homePath={paths.advisorHome}
      tabs={[
        { name: 'index', title: 'Ana sayfa', icon: House },
        { name: 'ogrenciler', title: 'Öğrencilerim', icon: Users, stack: true },
        {
          name: 'randevular',
          title: 'Randevular',
          icon: Calendar,
          stack: true,
          badge: badge(summary.data?.pendingAppointmentCount),
          badgeLabel: 'bekleyen talep',
        },
        { name: 'bildirimler', title: 'Bildirimler', icon: Bell, badge: badge(summary.data?.unreadCount) },
      ]}
      hidden={[
        { name: 'belgeler', title: 'Belgeler' },
        // Belge kategorileri (8.6): liste → form; belgeler ekranından açılır
        { name: 'kategoriler', title: 'Belge kategorileri', stack: true },
      ]}
    />
  )
}
