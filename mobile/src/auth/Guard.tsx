import { Redirect, type Href } from 'expo-router'
import type { ReactNode } from 'react'
import { useAuth } from './AuthContext'
import { landingPathFor, paths } from './paths'

/** Kullanıcının şu an bulunması gereken ekran: oturum yoksa giriş, varsa kurulum adımı veya rolün ana ekranı. */
export function useExpectedPath(): string {
  const { status, user } = useAuth()
  return status === 'authenticated' && user ? landingPathFor(user) : paths.login
}

/**
 * Ekranı yalnızca kullanıcının bulunması gereken yer burasıysa gösterir; değilse oraya yönlendirir.
 * Böylece kurulum sırası (şifre → KVKK) atlanamaz ve bir rol başka rolün ekranlarına giremez.
 * Bu yalnızca arayüz düzenidir; asıl yetki kontrolü sunucudadır.
 */
export function Guard({ path, children }: { path: string; children: ReactNode }) {
  const expected = useExpectedPath()
  if (expected !== path) {
    return <Redirect href={expected as Href} />
  }
  return children
}
