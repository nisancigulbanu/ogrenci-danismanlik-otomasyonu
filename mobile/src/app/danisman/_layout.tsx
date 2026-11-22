import { Bell, Calendar, House, Users } from 'lucide-react-native'
import { paths } from '../../auth/paths'
import { RoleTabs } from '../../components/RoleTabs'

/** Danışman sekmeleri (rapor Bölüm 12 mobil: ana sayfa, öğrenci detayı, randevu yönetimi, bildirimler). */
export default function AdvisorLayout() {
  return (
    <RoleTabs
      homePath={paths.advisorHome}
      tabs={[
        { name: 'index', title: 'Ana sayfa', icon: House },
        { name: 'ogrenciler', title: 'Öğrencilerim', icon: Users },
        { name: 'randevular', title: 'Randevular', icon: Calendar },
        { name: 'bildirimler', title: 'Bildirimler', icon: Bell },
      ]}
    />
  )
}
