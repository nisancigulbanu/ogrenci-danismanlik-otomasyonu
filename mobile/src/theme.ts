/**
 * Ortak tema: renk, yazı ve ölçü değerleri. Web'deki "web/src/styles/tokens.css" ile aynı değerlerdir; tasarımlar
 * "Danışmanlık Otomasyonu Ekranları-png/" klasöründen alınmıştır. Ekranlarda renk veya ölçü doğrudan yazılmaz.
 */
export const colors = {
  // Koyu lacivert (web'deki sol menü; mobilde üst başlık ve sekme çubuğu vurgusu)
  navy: '#13314d',
  navyActive: '#1e4a70',

  primary: '#1e5a8a',
  primaryPressed: '#123e61',
  primarySoft: '#e8f0f7',

  bgPage: '#f5f6f8',
  surface: '#ffffff',
  surfaceObs: '#f0f2f5', // OBİS'ten gelen salt okunur alanlar

  border: '#e2e5ea',
  borderInput: '#d5dae1',
  divider: '#eef0f3',

  text: '#18202b',
  textSecondary: '#3d4654',
  textSubtle: '#4a5361',
  textMuted: '#5b6573',
  textOnPrimary: '#ffffff',

  // Açılır pencerenin arkasındaki karartma
  overlay: 'rgba(24, 32, 43, 0.45)',

  // Turuncu = dikkat/risk (kırmızı kullanılmaz), yeşil = olumlu
  warning: '#a9480f',
  warningSoft: '#fcefe6',
  success: '#1f6e46',
  successSoft: '#e6f4ec',
} as const

/** IBM Plex Sans ağırlıkları (app/_layout.tsx'te yüklenir). */
export const fonts = {
  regular: 'IBMPlexSans_400Regular',
  medium: 'IBMPlexSans_500Medium',
  semibold: 'IBMPlexSans_600SemiBold',
} as const

export const fontSizes = {
  xs: 12,
  sm: 13,
  md: 14,
  lg: 15,
  title: 17,
  page: 24,
} as const

export const radii = {
  sm: 6,
  md: 8,
  lg: 12,
} as const

export const spacing = {
  xs: 4,
  sm: 8,
  md: 12,
  lg: 16,
  xl: 24,
} as const

/** Dokunma hedefi: en az 44 pt (erişilebilirlik). */
export const controlHeight = 48
