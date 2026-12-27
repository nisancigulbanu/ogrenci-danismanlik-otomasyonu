/**
 * Hızlı giriş için demo hesaplar (sunum kolaylığı; web'deki `lib/demoAccounts.ts` ile aynı). Hesaplar okulun test
 * servisindeki kurgusal kişilerdir (README "Demo hesaplar"). Giriş ekranında yalnızca geliştirme sürümünde (`__DEV__`)
 * ya da `EXPO_PUBLIC_DEMO_LOGIN=true` ile görünür; yayın sürümünde gösterilmez.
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

export const showDemoLogin = __DEV__ || process.env.EXPO_PUBLIC_DEMO_LOGIN === 'true'
