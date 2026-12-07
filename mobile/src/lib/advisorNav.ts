import { paths } from '../auth/paths'
import { go } from './nav'

/** Öğrenci detayının adresi (Öğrencilerim sekmesinin Stack'i). */
export const studentPath = (id: number) => `${paths.advisorStudents}/${id}`

/** Görüşme notu formunun adresi (yeni not; düzenlemede notId parametresi eklenir). */
export const notePath = (studentId: number) => `${paths.advisorStudents}/${studentId}/not`

/** Öğrenciye mail yazma ekranı (8.7). */
export const emailPath = (studentId: number) => `${paths.advisorStudents}/${studentId}/mail`

/** "Başka saat öner" ekranına talep bilgisiyle gidilir (ayrı istek gerekmez). */
export function openPropose(item: { id: number; firstName: string; lastName: string; date: string; startTime: string }) {
  go({
    pathname: paths.advisorPropose,
    params: { id: String(item.id), ogrenci: `${item.firstName} ${item.lastName}`, tarih: item.date, saat: item.startTime },
  })
}
