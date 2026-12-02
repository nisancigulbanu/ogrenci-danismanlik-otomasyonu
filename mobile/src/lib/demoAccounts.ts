/**
 * Hızlı giriş için demo hesaplar (sunum kolaylığı; web'deki `lib/demoAccounts.ts` ile aynı). Hesaplar sahte OBİS
 * servisindeki sahte kişilerdir, şifre herkes için aynıdır (README "Demo hesaplar"). Giriş ekranında yalnızca
 * geliştirme sürümünde (`__DEV__`) ya da `EXPO_PUBLIC_DEMO_LOGIN=true` ile görünür; yayın sürümünde gösterilmez.
 */
export const DEMO_PASSWORD = 'Demo123!'

export interface DemoAccount {
  role: string
  name: string
  email: string
}

export const demoAccounts: DemoAccount[] = [
  { role: 'Öğrenci', name: 'Mehmet Yılmaz', email: '220201034@ogr.selcuk.edu.tr' },
  { role: 'Danışman', name: 'Ayşe Kaya', email: 'ayse.kaya@selcuk.edu.tr' },
  { role: 'Bölüm başkanı', name: 'Furkan Sarı', email: 'furkan.sari2@selcuk.edu.tr' },
]

export const showDemoLogin = __DEV__ || process.env.EXPO_PUBLIC_DEMO_LOGIN === 'true'
