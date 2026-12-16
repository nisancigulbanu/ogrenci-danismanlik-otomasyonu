import {
  Archive,
  Calendar,
  ChartColumn,
  ClipboardList,
  Clock,
  FileText,
  House,
  Mail,
  PlugZap,
  RefreshCw,
  ScrollText,
  Settings,
  UserCog,
  Users,
  type LucideIcon,
} from 'lucide-react'
import type { Role } from '../api/types'

export interface NavItem {
  path: string
  label: string
  icon: LucideIcon
  /** Ekran henüz yoksa ekleneceği yol haritası adımı (yer tutucu sayfada gösterilir). */
  plannedStep?: string
  /** Menüde bekleyen iş sayısı rozeti (bildirim özetinden; tasarım 4'teki "Randevular 3"). */
  badge?: 'appointments' | 'documents'
}

/** Role göre sol menü. Yönetim ekranları yalnızca web'dedir; mesajlaşma askıda olduğu için yer almaz. */
export const navigationByRole: Record<Role, NavItem[]> = {
  Advisor: [
    { path: '/panel', label: 'Panel', icon: House },
    { path: '/ogrencilerim', label: 'Öğrencilerim', icon: Users },
    { path: '/randevular', label: 'Randevular', icon: Calendar, badge: 'appointments' },
    { path: '/belgeler', label: 'Belgeler', icon: FileText, badge: 'documents' },
    { path: '/mailler', label: 'Mailler', icon: Mail },
    { path: '/arsiv', label: 'Arşiv', icon: Archive },
    { path: '/raporlar', label: 'Raporlar', icon: ChartColumn, plannedStep: 'sonraki sürüm' },
  ],
  Student: [
    { path: '/ana-sayfa', label: 'Ana sayfa', icon: House },
    { path: '/randevularim', label: 'Randevularım', icon: Calendar },
    { path: '/belgelerim', label: 'Belgelerim', icon: FileText },
    { path: '/bilgi-formum', label: 'Bilgi formum', icon: ClipboardList },
  ],
  DepartmentAdmin: [
    { path: '/ogrenciler', label: 'Öğrenciler', icon: Users },
    { path: '/bolum-arsivi', label: 'Arşiv', icon: Archive },
    { path: '/danisman-atama', label: 'Danışman atamaları', icon: UserCog },
    { path: '/gorusme-saatleri', label: 'Görüşme saatleri', icon: Clock },
    { path: '/ayarlar', label: 'Bölüm ayarları', icon: Settings },
    { path: '/obis-baglantisi', label: 'OBİS bağlantısı', icon: PlugZap },
  ],
  SystemAdmin: [
    { path: '/kullanicilar', label: 'Kullanıcılar', icon: Users, plannedStep: 'sonraki sürüm' },
    { path: '/senkronizasyon', label: 'OBİS senkronizasyonu', icon: RefreshCw },
    { path: '/obis-baglantisi', label: 'OBİS bağlantısı', icon: PlugZap },
    { path: '/islem-kayitlari', label: 'İşlem kayıtları', icon: ScrollText, plannedStep: 'sonraki sürüm' },
  ],
}

export const roleLabels: Record<Role, string> = {
  Student: 'Öğrenci',
  Advisor: 'Danışman',
  DepartmentAdmin: 'Bölüm başkanı',
  SystemAdmin: 'Sistem yöneticisi',
}

/** Kullanıcının ilk rolüne göre menü (her kullanıcının tek rolü vardır). */
export function navigationFor(roles: readonly string[]): { role: Role; items: NavItem[] } | null {
  const role = (Object.keys(navigationByRole) as Role[]).find((r) => roles.includes(r))
  return role ? { role, items: navigationByRole[role] } : null
}
