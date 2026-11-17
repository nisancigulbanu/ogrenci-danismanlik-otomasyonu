import {
  Calendar,
  ChartColumn,
  FileText,
  House,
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
  /** Ekranın ekleneceği yol haritası adımı (yer tutucu sayfada gösterilir). */
  plannedStep: string
}

/** Role göre sol menü. Yönetim ekranları yalnızca web'dedir; mesajlaşma askıda olduğu için yer almaz. */
export const navigationByRole: Record<Role, NavItem[]> = {
  Advisor: [
    { path: '/panel', label: 'Panel', icon: House, plannedStep: '2.5' },
    { path: '/ogrencilerim', label: 'Öğrencilerim', icon: Users, plannedStep: '1.8' },
    { path: '/randevular', label: 'Randevular', icon: Calendar, plannedStep: '3.1' },
    { path: '/raporlar', label: 'Raporlar', icon: ChartColumn, plannedStep: 'sonraki sürüm' },
  ],
  Student: [
    { path: '/ana-sayfa', label: 'Ana sayfa', icon: House, plannedStep: '3.4' },
    { path: '/randevularim', label: 'Randevularım', icon: Calendar, plannedStep: '3.1' },
    { path: '/belgelerim', label: 'Belgelerim', icon: FileText, plannedStep: '3.2' },
  ],
  DepartmentAdmin: [
    { path: '/ogrenciler', label: 'Öğrenciler', icon: Users, plannedStep: '1.8' },
    { path: '/danisman-atama', label: 'Danışman atama', icon: UserCog, plannedStep: '2.2' },
    { path: '/ayarlar', label: 'Müfredat ve ayarlar', icon: Settings, plannedStep: '2.3–2.4' },
  ],
  SystemAdmin: [
    { path: '/kullanicilar', label: 'Kullanıcılar', icon: Users, plannedStep: 'sonraki sürüm' },
    { path: '/senkronizasyon', label: 'OBİS senkronizasyonu', icon: RefreshCw, plannedStep: '4.2' },
    { path: '/islem-kayitlari', label: 'İşlem kayıtları', icon: ScrollText, plannedStep: 'sonraki sürüm' },
  ],
}

export const roleLabels: Record<Role, string> = {
  Student: 'Öğrenci',
  Advisor: 'Danışman',
  DepartmentAdmin: 'Bölüm yetkilisi',
  SystemAdmin: 'Sistem yöneticisi',
}

/** Kullanıcının ilk rolüne göre menü (her kullanıcının tek rolü vardır). */
export function navigationFor(roles: readonly string[]): { role: Role; items: NavItem[] } | null {
  const role = (Object.keys(navigationByRole) as Role[]).find((r) => roles.includes(r))
  return role ? { role, items: navigationByRole[role] } : null
}
