import { Redirect, type Href } from 'expo-router'
import { useExpectedPath } from '../auth/Guard'

/** Açılış adresi: kullanıcıyı giriş, kurulum adımı veya rolünün ana ekranına yönlendirir. */
export default function Index() {
  const expected = useExpectedPath()
  return <Redirect href={expected as Href} />
}
