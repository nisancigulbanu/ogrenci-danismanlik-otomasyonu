import { LogOut, type LucideIcon } from 'lucide-react-native'
import { Tabs } from 'expo-router/js-tabs'
import { Pressable, StyleSheet } from 'react-native'
import { useAuth } from '../auth/AuthContext'
import { Guard } from '../auth/Guard'
import { colors, fontSizes, fonts, spacing } from '../theme'
import { AppText } from './ui'

export interface TabItem {
  /** Dosya adı (expo-router rotası): "index", "randevular" ... */
  name: string
  title: string
  icon: LucideIcon
}

/**
 * Rolün sekmeli kabuğu: yalnızca o rolün ana ekranı beklenen yer olduğunda açılır (Guard). Üst başlıkta çıkış düğmesi.
 * Öğrenci ve danışman aynı kabuğu farklı sekmelerle kullanır.
 */
export function RoleTabs({ homePath, tabs }: { homePath: string; tabs: TabItem[] }) {
  return (
    <Guard path={homePath}>
      <Tabs
        screenOptions={{
          headerStyle: { backgroundColor: colors.navy },
          headerTintColor: colors.textOnPrimary,
          headerTitleStyle: { fontFamily: fonts.semibold, fontSize: fontSizes.title },
          headerRight: () => <LogoutButton />,
          tabBarActiveTintColor: colors.primary,
          tabBarInactiveTintColor: colors.textMuted,
          tabBarLabelStyle: { fontFamily: fonts.medium, fontSize: fontSizes.xs },
          sceneStyle: { backgroundColor: colors.bgPage },
        }}
      >
        {tabs.map(({ name, title, icon: Icon }) => (
          <Tabs.Screen
            key={name}
            name={name}
            options={{ title, tabBarIcon: ({ color, size }) => <Icon color={color} size={size} /> }}
          />
        ))}
      </Tabs>
    </Guard>
  )
}

function LogoutButton() {
  const { logout } = useAuth()
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityLabel="Çıkış yap"
      onPress={() => void logout()}
      style={styles.logout}
      hitSlop={8}
    >
      <LogOut size={18} color={colors.textOnPrimary} />
      <AppText weight="medium" style={styles.logoutText}>
        Çıkış
      </AppText>
    </Pressable>
  )
}

const styles = StyleSheet.create({
  logout: { flexDirection: 'row', alignItems: 'center', gap: spacing.xs, paddingHorizontal: spacing.lg },
  logoutText: { color: colors.textOnPrimary, fontSize: fontSizes.md },
})
