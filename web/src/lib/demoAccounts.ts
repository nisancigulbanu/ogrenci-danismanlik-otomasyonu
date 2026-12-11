/**
 * Hızlı giriş için demo hesaplar (sunum ve deneme kolaylığı). Hesaplar seçili OBİS kaynağındaki kurgusal kişilerdir:
 * - "Mock": sahte OBİS servisi (ObisMock, okulun test servisinin sözleşmesiyle; README "Demo hesaplar"),
 * - "School": okulun test servisi (https://tf.selcuk.edu.tr/testapi; veriler kurgusal, şifreler servisin belgesinden).
 * Giriş ekranında yalnızca geliştirme sunucusunda (`npm run dev`) ya da `VITE_DEMO_LOGIN=true` ile derlenince görünür;
 * gerçek kurulumda gösterilmez.
 */
export interface DemoAccount {
  role: string
  name: string
  email: string
  password: string
}

const STAFF_PASSWORD = 'Danisman2026!'
const STUDENT_PASSWORD = 'Ogrenci2026!'

export const demoAccountsBySource: Record<string, DemoAccount[]> = {
  Mock: [
    { role: 'Öğrenci', name: 'Mehmet Yılmaz', email: '220201034@ogr.selcuk.edu.tr', password: STUDENT_PASSWORD },
    { role: 'Danışman', name: 'Ayşe Kaya', email: 'akaya@selcuk.edu.tr', password: STAFF_PASSWORD },
    { role: 'Bölüm başkanı', name: 'Furkan Sarı', email: 'fsari@selcuk.edu.tr', password: STAFF_PASSWORD },
    { role: 'Sistem yöneticisi', name: 'Sistem Yöneticisi', email: 'sistem.yonetici@selcuk.edu.tr', password: STAFF_PASSWORD },
  ],
  // Okulun test servisinin test verileri sayfasından (/testapi/test-verileri, sürüm 2.1); bölüm 033001
  School: [
    { role: 'Öğrenci', name: 'Elif Yıldırım', email: '233301905@ogr.selcuk.edu.tr', password: STUDENT_PASSWORD },
    { role: 'Danışman', name: 'Ecrin Karaca', email: 'ekaraca@selcuk.edu.tr', password: STAFF_PASSWORD },
    { role: 'Bölüm başkanı', name: 'Onur Ekinci', email: 'oekinci@selcuk.edu.tr', password: 'Kestane73-' },
  ],
}

/** Kaynak seçici yoksa (ör. VITE_DEMO_LOGIN ile derlenmiş sürüm) sahte OBİS hesapları gösterilir. */
export const DEFAULT_DEMO_SOURCE = 'Mock'

export function demoAccountsFor(source: string | null | undefined): DemoAccount[] {
  return demoAccountsBySource[source ?? DEFAULT_DEMO_SOURCE] ?? demoAccountsBySource[DEFAULT_DEMO_SOURCE]
}

export const showDemoLogin = import.meta.env.DEV || import.meta.env.VITE_DEMO_LOGIN === 'true'
