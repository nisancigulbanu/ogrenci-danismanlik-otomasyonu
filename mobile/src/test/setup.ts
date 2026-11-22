/* Jest ortamı: cihaz modüllerinin bellek içi sahteleri. */

// Güvenli depo: testler içeriğini secureStoreMock ile okur/yazar
jest.mock('expo-secure-store', () => {
  const store = new Map<string, string>()
  return {
    __store: store,
    getItemAsync: jest.fn(async (key: string) => store.get(key) ?? null),
    setItemAsync: jest.fn(async (key: string, value: string) => {
      store.set(key, value)
    }),
    deleteItemAsync: jest.fn(async (key: string) => {
      store.delete(key)
    }),
  }
})

// İkonlar (ESM paketi) testte boş bileşen; anlamı her zaman yanındaki metin taşır
jest.mock('lucide-react-native', () => {
  const Icon = () => null
  return new Proxy({}, { get: (_target, key) => (key === '__esModule' ? true : Icon) })
})

// Yazı tipleri testte yüklenmiş sayılır
jest.mock('@expo-google-fonts/ibm-plex-sans', () => ({
  useFonts: () => [true, null],
  IBMPlexSans_400Regular: 0,
  IBMPlexSans_500Medium: 0,
  IBMPlexSans_600SemiBold: 0,
}))
