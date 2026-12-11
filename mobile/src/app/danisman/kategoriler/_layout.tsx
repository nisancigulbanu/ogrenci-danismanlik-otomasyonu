import { router, Stack } from 'expo-router'
import { BackButton, headerStyleOptions, LogoutButton } from '../../../components/header'
import { colors } from '../../../theme'

export const unstable_settings = { initialRouteName: 'index' }

/** Belge kategorileri (8.6; sekme çubuğunda yok, belgeler ekranından açılır): liste → yeni / düzenle formu. */
export default function CategoriesStack() {
  return (
    <Stack screenOptions={{ ...headerStyleOptions, contentStyle: { backgroundColor: colors.bgPage } }}>
      <Stack.Screen
        name="index"
        options={{
          title: 'Belge kategorileri',
          headerLeft: () => <BackButton onPress={() => router.back()} />,
          headerRight: () => <LogoutButton />,
        }}
      />
      <Stack.Screen name="form" options={{ title: 'Belge kategorisi' }} />
    </Stack>
  )
}
