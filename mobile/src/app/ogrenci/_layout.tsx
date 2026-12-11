import { Bell, Calendar, FileText, House } from 'lucide-react-native'
import { useAuth } from '../../auth/AuthContext'
import { areaFor, paths } from '../../auth/paths'
import { RoleTabs } from '../../components/RoleTabs'
import { useNotificationSummary } from '../../hooks/notifications'
import { badgeCount } from '../../lib/notifications'

/** Öğrenci sekmeleri (rapor Bölüm 12 mobil: ana sayfa, randevu, belge, bildirimler). */
export default function StudentLayout() {
  const { user } = useAuth()
  // Rozet yalnızca öğrenci oturumunda sorgulanır (başka rol bu düzene düşerse Guard yönlendirir)
  const summary = useNotificationSummary(user !== null && areaFor(user) === 'student')
  const unread = summary.data?.unreadCount ?? 0
  return (
    <RoleTabs
      homePath={paths.studentHome}
      tabs={[
        { name: 'index', title: 'Ana sayfa', icon: House },
        { name: 'randevular', title: 'Randevularım', icon: Calendar, stack: true },
        { name: 'belgeler', title: 'Belgelerim', icon: FileText, stack: true },
        { name: 'bildirimler', title: 'Bildirimler', icon: Bell, badge: unread > 0 ? badgeCount(unread) : undefined },
      ]}
      hidden={[
        { name: 'notlar', title: 'Görüşme notları' },
        { name: 'bilgi-formu', title: 'Bilgi formum' },
        { name: 'danismana-mail', title: 'Danışmanıma mail' },
      ]}
    />
  )
}
