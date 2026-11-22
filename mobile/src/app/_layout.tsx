import {
  IBMPlexSans_400Regular,
  IBMPlexSans_500Medium,
  IBMPlexSans_600SemiBold,
  useFonts,
} from '@expo-google-fonts/ibm-plex-sans'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { Stack } from 'expo-router'
import { StatusBar } from 'expo-status-bar'
import { useEffect, useState } from 'react'
import { StyleSheet, View } from 'react-native'
import { SafeAreaProvider } from 'react-native-safe-area-context'
import { NetworkError } from '../api/client'
import { AuthProvider, useAuth } from '../auth/AuthContext'
import { useAppFocusManager } from '../hooks/notifications'
import { AppText, Button, Loading, Screen } from '../components/ui'
import { colors, fontSizes, spacing } from '../theme'

/** Yazı tiplerinin en fazla beklenme süresi. */
const FONT_WAIT_MS = 4000

function useTimeout(ms: number): boolean {
  const [over, setOver] = useState(false)
  useEffect(() => {
    const timer = setTimeout(() => setOver(true), ms)
    return () => clearTimeout(timer)
  }, [ms])
  return over
}

/** Kök düzen: yazı tipi, sorgu önbelleği ve oturum sağlayıcıları; oturum durumuna göre açılış ekranı. */
export default function RootLayout() {
  const [fontsLoaded, fontError] = useFonts({ IBMPlexSans_400Regular, IBMPlexSans_500Medium, IBMPlexSans_600SemiBold })
  // Yalnızca bağlantı hatası bir kez yeniden denenir; sunucunun 4xx yanıtı (yetki yok, bulunamadı) tekrar denemekle değişmez
  const [queryClient] = useState(
    () => new QueryClient({ defaultOptions: { queries: { retry: (failures, error) => error instanceof NetworkError && failures < 1 } } }),
  )
  const fontWaitOver = useTimeout(FONT_WAIT_MS)
  // Uygulama ön plana dönünce sorgular yenilenir; arka planda periyodik sorgu yapılmaz
  useAppFocusManager()

  // Yazı tipi yüklenemezse ya da gecikirse sistem yazı tipiyle devam edilir (boş ekranda kalınmaz)
  if (!fontsLoaded && !fontError && !fontWaitOver) {
    return <Loading label="Uygulama açılıyor" />
  }
  return (
    <SafeAreaProvider>
      <QueryClientProvider client={queryClient}>
        <AuthProvider>
          <StatusBar style="dark" />
          <SessionGate />
        </AuthProvider>
      </QueryClientProvider>
    </SafeAreaProvider>
  )
}

/** Kayıtlı oturum kontrol edilirken bekleme, sunucuya ulaşılamazsa "Tekrar dene"; aksi hâlde ekranlar. */
function SessionGate() {
  const { status } = useAuth()
  if (status === 'loading') {
    return <Loading label="Oturum kontrol ediliyor" />
  }
  if (status === 'unreachable') {
    return <UnreachableScreen />
  }
  return <Stack screenOptions={{ headerShown: false, contentStyle: { backgroundColor: colors.bgPage } }} />
}

/**
 * Kayıtlı oturum var ama sunucuya ulaşılamadı (ağ yok, zaman aşımı, sunucu hatası). Token silinmez; bağlantı
 * düzelince "Tekrar dene" oturumu yeniden giriş istemeden geri getirir.
 */
function UnreachableScreen() {
  const { retry } = useAuth()
  const [busy, setBusy] = useState(false)
  return (
    <Screen scroll={false}>
      <View style={styles.center}>
        <AppText weight="semibold" style={styles.title} accessibilityRole="header">
          Sunucuya bağlanılamadı
        </AppText>
        <AppText style={styles.body}>
          İnternet bağlantınızı kontrol edip tekrar deneyin. Oturumunuz bu cihazda kayıtlı; yeniden giriş yapmanız
          gerekmez.
        </AppText>
        <Button
          title="Tekrar dene"
          loading={busy}
          onPress={async () => {
            setBusy(true)
            try {
              await retry()
            } finally {
              setBusy(false)
            }
          }}
        />
      </View>
    </Screen>
  )
}

const styles = StyleSheet.create({
  center: { flex: 1, justifyContent: 'center', gap: spacing.lg },
  title: { fontSize: fontSizes.page, textAlign: 'center' },
  body: { fontSize: fontSizes.lg, color: colors.textMuted, textAlign: 'center' },
})
