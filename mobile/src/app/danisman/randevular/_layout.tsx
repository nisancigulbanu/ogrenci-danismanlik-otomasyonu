import { Stack } from 'expo-router'
import { headerStyleOptions, LogoutButton } from '../../../components/header'
import { colors } from '../../../theme'

export const unstable_settings = { initialRouteName: 'index' }

/** Randevular sekmesi: görünümler → başka saat öner. */
export default function AdvisorAppointmentsStack() {
  return (
    <Stack screenOptions={{ ...headerStyleOptions, contentStyle: { backgroundColor: colors.bgPage } }}>
      <Stack.Screen name="index" options={{ title: 'Randevular', headerRight: () => <LogoutButton /> }} />
      <Stack.Screen name="oner" options={{ title: 'Başka saat öner' }} />
    </Stack>
  )
}
