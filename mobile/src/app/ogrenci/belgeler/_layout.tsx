import { Stack } from 'expo-router'
import { headerStyleOptions, LogoutButton } from '../../../components/header'
import { colors } from '../../../theme'

/** Belgelerim sekmesi: liste → yükleme formu (geri tuşu listeye döner). */
export default function DocumentsStack() {
  return (
    <Stack screenOptions={{ ...headerStyleOptions, contentStyle: { backgroundColor: colors.bgPage } }}>
      <Stack.Screen name="index" options={{ title: 'Belgelerim', headerRight: () => <LogoutButton /> }} />
      <Stack.Screen name="yukle" options={{ title: 'Belge yükle' }} />
    </Stack>
  )
}
