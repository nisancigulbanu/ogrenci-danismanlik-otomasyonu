/**
 * Hızlı giriş için demo hesaplar (sunum ve deneme kolaylığı). Hesaplar okulun test servisindeki kurgusal kişilerdir
 * (https://tf.selcuk.edu.tr/testapi, bölüm 033001); şifreler servisin test verileri sayfasındandır.
 * Giriş ekranında yalnızca geliştirme sunucusunda (`npm run dev`) ya da `VITE_DEMO_LOGIN=true` ile derlenince görünür;
 * gerçek kurulumda gösterilmez.
 */
export interface DemoAccount {
  role: string
  name: string
  email: string
  password: string
}

export const demoAccounts: DemoAccount[] = [
  { role: 'Öğrenci', name: 'Elif Yıldırım', email: '233301905@ogr.selcuk.edu.tr', password: 'Ogrenci2026!' },
  { role: 'Danışman', name: 'Ecrin Karaca', email: 'ekaraca@selcuk.edu.tr', password: 'Danisman2026!' },
  { role: 'Bölüm başkanı', name: 'Onur Ekinci', email: 'oekinci@selcuk.edu.tr', password: 'Kestane73-' },
]

export const showDemoLogin = import.meta.env.DEV || import.meta.env.VITE_DEMO_LOGIN === 'true'
