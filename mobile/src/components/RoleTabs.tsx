import type { LucideIcon } from 'lucide-react-native'
import { router } from 'expo-router'
import { Tabs } from 'expo-router/js-tabs'
import { Guard } from '../auth/Guard'
import { colors, fontSizes, fonts } from '../theme'
import { BackButton, headerStyleOptions, LogoutButton } from './header'

export interface TabItem {
  /** Dosya veya klasör adı (expo-router rotası): "index", "randevular" ... */
  name: string
  title: string
  icon: LucideIcon
  /** Sekme kendi içinde Stack ise (liste → form) başlığı Stack çizer. */
  stack?: boolean
  /** Sekme rozeti (okunmamış sayısı); 0 veya boşsa gösterilmez. */
  badge?: string
  /** Rozetin ekran okuyucudaki anlamı (varsayılan "okunmamış") */
  badgeLabel?: string
}

/** Sekme çubuğunda görünmeyen ama sekmeli kabuk içinde açılan ekran (ör. tüm görüşme notları). */
export interface HiddenRoute {
  name: string
  title: string
  /** Ekran kendi içinde Stack ise (liste → form) başlığı ve geri düğmesini Stack çizer. */
  stack?: boolean
}

/**
 * Rolün sekmeli kabuğu: yalnızca o rolün ana ekranı beklenen yer olduğunda açılır (Guard). Üst başlıkta çıkış düğmesi.
 * Öğrenci ve danışman aynı kabuğu farklı sekmelerle kullanır. Geri tuşu ziyaret sırasına göre önceki sekmeye döner.
 */
export function RoleTabs({ homePath, tabs, hidden = [] }: { homePath: string; tabs: TabItem[]; hidden?: HiddenRoute[] }) {
  return (
    <Guard path={homePath}>
      <Tabs
        backBehavior="history"
        screenOptions={{
          ...headerStyleOptions,
          headerRight: () => <LogoutButton />,
          tabBarActiveTintColor: colors.primary,
          tabBarInactiveTintColor: colors.textMuted,
          tabBarLabelStyle: { fontFamily: fonts.medium, fontSize: fontSizes.xs },
          tabBarBadgeStyle: { backgroundColor: colors.warning, color: colors.textOnPrimary, fontFamily: fonts.semibold },
          sceneStyle: { backgroundColor: colors.bgPage },
        }}
      >
        {tabs.map(({ name, title, icon: Icon, stack, badge, badgeLabel = 'okunmamış' }) => (
          <Tabs.Screen
            key={name}
            name={name}
            options={{
              title,
              headerShown: !stack,
              // Sekmeye yeniden basılınca iç Stack listeye döner; başka sekmeye geçince form açık kalmaz
              popToTopOnBlur: stack,
              tabBarBadge: badge,
              tabBarAccessibilityLabel: badge ? `${title}, ${badge} ${badgeLabel}` : title,
              tabBarIcon: ({ color, size }) => <Icon color={color} size={size} />,
            }}
          />
        ))}
        {hidden.map(({ name, title, stack }) => (
          <Tabs.Screen
            key={name}
            name={name}
            options={{
              title,
              headerShown: !stack,
              // Ayrılınca iç Stack listeye döner; form yeniden açıldığında eski değerlerle gelmez
              popToTopOnBlur: stack,
              // Sekme çubuğunda düğmesi çizilmez. (href: null js-tabs'te rotayı gezinilemez yapıyor; bu yüzden kullanılmadı.)
              tabBarButton: () => null,
              tabBarItemStyle: { display: 'none' },
              headerLeft: () => <BackButton onPress={() => router.back()} />,
            }}
          />
        ))}
      </Tabs>
    </Guard>
  )
}
