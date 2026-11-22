import { paths, type MobileArea } from '../auth/paths'

/**
 * Bildirimdeki bağlantı sunucuda web adresi olarak üretilir ("/randevularim"). Mobilde karşılığı olan ekrana gidilir;
 * karşılığı olmayan adreste null döner ve kullanıcı bildirimler ekranında kalır (K-88). Eşleme role göredir.
 */
const routes: Record<'student' | 'advisor', Record<string, string>> = {
  student: {
    '/randevularim': paths.studentAppointments,
    '/belgelerim': paths.studentDocuments,
    '/ana-sayfa': paths.studentHome,
  },
  advisor: {
    '/randevular': paths.advisorAppointments,
    '/belgeler': paths.advisorDocuments,
    '/ogrencilerim': paths.advisorStudents,
    '/panel': paths.advisorHome,
  },
}

/** Mobilde de anlamı olan sorgu değerleri: yalnızca öğrenci listesinin durum filtresi. */
function keptQuery(query: string): string {
  const durum = new URLSearchParams(query).get('durum')
  return durum === 'dikkat' || durum === 'normal' ? `?durum=${durum}` : ''
}

export function mobileRouteFor(link: string, area: MobileArea = 'student'): string | null {
  if (area === 'webOnly') return null
  const [rawPath, query = ''] = link.split('?')
  const path = rawPath.replace(/\/+$/, '')
  const route = routes[area][path]
  if (!route) return null
  return route === paths.advisorStudents ? route + keptQuery(query) : route
}
