import type { Role, UserInfo } from '../api/types'

/** Giriş sonrası gidilecek ilk sayfa. Sıra sunucudaki hesap kapısıyla aynıdır: önce şifre, sonra KVKK. */
export function landingPathFor(user: UserInfo): string {
  if (user.mustChangePassword) return '/sifre-degistir'
  if (user.kvkkConsentRequired) return '/kvkk'
  return homePathFor(user)
}

/** Rolün ana sayfası. */
export function homePathFor(user: UserInfo): string {
  const roles = user.roles as Role[]
  if (roles.includes('Advisor')) return '/panel'
  if (roles.includes('Student')) return '/ana-sayfa'
  if (roles.includes('DepartmentAdmin')) return '/ogrenciler'
  return '/senkronizasyon'
}
