import type { Role, UserInfo } from '../api/types'

/** Ekran adresleri (expo-router; parantezli grup adları adrese girmez). */
export const paths = {
  login: '/giris',
  changePassword: '/sifre-degistir',
  kvkk: '/kvkk',
  webOnly: '/web-gerekli',
  studentHome: '/ogrenci',
  studentAppointments: '/ogrenci/randevular',
  studentNewAppointment: '/ogrenci/randevular/yeni',
  studentDocuments: '/ogrenci/belgeler',
  studentUpload: '/ogrenci/belgeler/yukle',
  studentNotes: '/ogrenci/notlar',
  studentNotifications: '/ogrenci/bildirimler',
  advisorHome: '/danisman',
  advisorStudents: '/danisman/ogrenciler',
  advisorAppointments: '/danisman/randevular',
  advisorPropose: '/danisman/randevular/oner',
  advisorDocuments: '/danisman/belgeler',
  advisorNotifications: '/danisman/bildirimler',
} as const

/** Uygulamanın rol grupları: öğrenci ve danışman mobil kullanır; yönetim rolleri yalnızca web'dedir (CLAUDE.md ilke 6). */
export type MobileArea = 'student' | 'advisor' | 'webOnly'

export function areaFor(user: UserInfo): MobileArea {
  const roles = user.roles as Role[]
  if (roles.includes('Advisor')) return 'advisor'
  if (roles.includes('Student')) return 'student'
  return 'webOnly'
}

/** Rolün ana ekranı. */
export function homePathFor(user: UserInfo): string {
  switch (areaFor(user)) {
    case 'advisor':
      return paths.advisorHome
    case 'student':
      return paths.studentHome
    case 'webOnly':
      return paths.webOnly
  }
}

/** Giriş sonrası gidilecek ilk ekran. Sıra sunucudaki hesap kapısıyla aynıdır: önce şifre, sonra KVKK (K-7). */
export function landingPathFor(user: UserInfo): string {
  if (user.mustChangePassword) return paths.changePassword
  if (user.kvkkConsentRequired) return paths.kvkk
  return homePathFor(user)
}
