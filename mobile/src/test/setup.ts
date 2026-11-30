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

// Dosya sistemi: indirme testlerde sahtelenir (File.downloadFileAsync); klasör oluşturma hiçbir şey yapmaz
jest.mock('expo-file-system', () => {
  const join = (parts: unknown[]) => parts.map((p) => (typeof p === 'string' ? p : (p as { uri: string }).uri)).join('/')
  class Directory {
    uri: string
    constructor(...parts: unknown[]) {
      this.uri = join(parts)
    }
    create() {}
  }
  class File {
    uri: string
    constructor(...parts: unknown[]) {
      this.uri = join(parts)
    }
    static downloadFileAsync = jest.fn(async (_url: string, target: { uri: string }) => ({ uri: target.uri }))
  }
  return { Directory, File, Paths: { cache: { uri: 'file:///cache' } } }
})

// Paylaş / birlikte aç sayfası
jest.mock('expo-sharing', () => ({
  isAvailableAsync: jest.fn(async () => true),
  shareAsync: jest.fn(async () => undefined),
}))

// Fotoğraf seçici (5.6): galeri ve kamera; her test kendi sonucunu verir
jest.mock('expo-image-picker', () => ({
  requestCameraPermissionsAsync: jest.fn(async () => ({ granted: true })),
  launchCameraAsync: jest.fn(async () => ({ canceled: true, assets: null })),
  launchImageLibraryAsync: jest.fn(async () => ({ canceled: true, assets: null })),
}))

// Dosya seçici: her test kendi sonucunu verir
jest.mock('expo-document-picker', () => ({
  getDocumentAsync: jest.fn(async () => ({ canceled: true, assets: null })),
}))

// Node'un FormData'sı dosya nesnesini metne çevirir; cihazdaki gibi React Native FormData kullanılır ({ uri, name, type })
global.FormData = jest.requireActual('react-native/Libraries/Network/FormData').default
