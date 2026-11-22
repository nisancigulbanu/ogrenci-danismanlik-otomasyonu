import { Stack } from 'expo-router'
import { headerStyleOptions, LogoutButton } from '../../../components/header'
import { colors } from '../../../theme'

/** Randevularım sekmesi: liste → yeni talep formu (geri tuşu listeye döner). */
export default function AppointmentsStack() {
  return (
    <Stack screenOptions={{ ...headerStyleOptions, contentStyle: { backgroundColor: colors.bgPage } }}>
      <Stack.Screen name="index" options={{ title: 'Randevularım', headerRight: () => <LogoutButton /> }} />
      <Stack.Screen name="yeni" options={{ title: 'Randevu talebi' }} />
    </Stack>
  )
}
