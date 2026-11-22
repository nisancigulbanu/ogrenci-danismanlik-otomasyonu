import { Monitor } from 'lucide-react-native'
import { StyleSheet, View } from 'react-native'
import { useAuth } from '../auth/AuthContext'
import { Guard } from '../auth/Guard'
import { paths } from '../auth/paths'
import { AppText, Button, Screen } from '../components/ui'
import { colors, fontSizes, spacing } from '../theme'

/** Bölüm yetkilisi ve sistem yöneticisi: yönetim ekranları yalnızca web'dedir (CLAUDE.md ilke 6, rapor Bölüm 4). */
export default function WebOnlyScreen() {
  return (
    <Guard path={paths.webOnly}>
      <WebOnly />
    </Guard>
  )
}

function WebOnly() {
  const { user, logout } = useAuth()
  return (
    <Screen scroll={false}>
      <View style={styles.center}>
        <Monitor size={40} color={colors.primary} />
        <AppText weight="semibold" style={styles.title} accessibilityRole="header">
          Yönetim ekranları web'de
        </AppText>
        <AppText style={styles.body}>
          {user?.displayName}, hesabınızla yapılan işlemler (danışman atama, müfredat ve ayarlar, kullanıcılar) yalnızca web
          uygulamasında yer alır. Mobil uygulama öğrenci ve danışmanların günlük işleri içindir.
        </AppText>
        <Button title="Çıkış yap" variant="secondary" onPress={() => void logout()} />
      </View>
    </Screen>
  )
}

const styles = StyleSheet.create({
  center: { flex: 1, justifyContent: 'center', alignItems: 'stretch', gap: spacing.lg },
  title: { fontSize: fontSizes.page, textAlign: 'center' },
  body: { fontSize: fontSizes.lg, color: colors.textMuted, textAlign: 'center' },
})
