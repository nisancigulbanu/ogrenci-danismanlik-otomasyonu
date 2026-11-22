import { paths } from '../auth/paths'

/**
 * Bildirimdeki bağlantı sunucuda web adresi olarak üretilir ("/randevularim"). Mobilde karşılığı olan ekrana gidilir;
 * karşılığı olmayan adreste null döner ve kullanıcı bildirimler ekranında kalır. Sorgu kısmı (?durum=...) dikkate alınmaz.
 * Danışman adresleri 3.5.3'te eklenecek.
 */
const studentRoutes: Record<string, string> = {
  '/randevularim': paths.studentAppointments,
  '/belgelerim': paths.studentDocuments,
  '/ana-sayfa': paths.studentHome,
}

export function mobileRouteFor(link: string): string | null {
  const path = link.split('?')[0].replace(/\/+$/, '')
  return studentRoutes[path] ?? null
}
