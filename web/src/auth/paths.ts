import type { Role, UserInfo } from '../api/types'

/** Giriş sonrası gidilecek ilk sayfa: KVKK onayı gerekiyorsa önce o (sunucudaki hesap kapısıyla aynı). */
export function landingPathFor(user: UserInfo): string {
  if (user.kvkkConsentRequired) return '/kvkk'
  return homePathFor(user)
}

/** Aktif rolün ana sayfası (oturumda tek aktif rol vardır; bölüm başkanı görünüm değiştirebilir). */
export function homePathFor(user: UserInfo): string {
  const roles = user.roles as Role[]
  if (roles.includes('Advisor')) return '/panel'
  if (roles.includes('Student')) return '/ana-sayfa'
  if (roles.includes('DepartmentAdmin')) return '/ogrenciler'
  return '/senkronizasyon'
}
