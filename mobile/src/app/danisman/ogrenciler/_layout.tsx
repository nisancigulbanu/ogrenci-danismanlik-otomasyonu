import { Stack } from 'expo-router'
import { headerStyleOptions, LogoutButton } from '../../../components/header'
import { colors } from '../../../theme'

/** Detaya ana sayfadan veya bildirimden doğrudan gelinse de altında liste olur; geri tuşu listeye döner. */
export const unstable_settings = { initialRouteName: 'index' }

/** Öğrencilerim sekmesi: liste → öğrenci detayı → görüşme notu formu / mail gönder. */
export default function StudentsStack() {
  return (
    <Stack screenOptions={{ ...headerStyleOptions, contentStyle: { backgroundColor: colors.bgPage } }}>
      <Stack.Screen name="index" options={{ title: 'Öğrencilerim', headerRight: () => <LogoutButton /> }} />
      <Stack.Screen name="[id]/index" options={{ title: 'Öğrenci' }} />
      <Stack.Screen name="[id]/not" options={{ title: 'Görüşme notu' }} />
      <Stack.Screen name="[id]/mail" options={{ title: 'Mail gönder' }} />
    </Stack>
  )
}
