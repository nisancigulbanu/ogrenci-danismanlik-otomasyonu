import { Bell, Calendar, FileText, House } from 'lucide-react-native'
import { paths } from '../../auth/paths'
import { RoleTabs } from '../../components/RoleTabs'

/** Öğrenci sekmeleri (rapor Bölüm 12 mobil: ana sayfa, randevu, belge, bildirimler). */
export default function StudentLayout() {
  return (
    <RoleTabs
      homePath={paths.studentHome}
      tabs={[
        { name: 'index', title: 'Ana sayfa', icon: House },
        { name: 'randevular', title: 'Randevularım', icon: Calendar },
        { name: 'belgeler', title: 'Belgelerim', icon: FileText },
        { name: 'bildirimler', title: 'Bildirimler', icon: Bell },
      ]}
    />
  )
}
