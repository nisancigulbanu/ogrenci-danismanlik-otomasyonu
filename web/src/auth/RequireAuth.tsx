import type { ReactNode } from 'react'
import { Navigate, useLocation } from 'react-router'
import { Spinner } from '../components/Spinner'
import { useAuth } from './useAuth'

type Step = 'password' | 'kvkk' | 'app'

/**
 * Giriş gerektiren sayfaları korur ve hesap kurulum sırasını uygular:
 * şifre değişikliği gerekiyorsa yalnızca şifre sayfası, sonra KVKK sayfası, sonra uygulama.
 * (Bu yalnızca kullanıcıyı doğru sayfaya yönlendirir; asıl kontrol sunucudaki hesap kapısındadır.)
 */
export function RequireAuth({ step, children }: { step: Step; children: ReactNode }) {
  const { status, user } = useAuth()
  const location = useLocation()

  if (status === 'loading') {
    return <Spinner fullPage label="Oturum kontrol ediliyor" />
  }
  if (!user) {
    return <Navigate to="/giris" replace state={{ from: location.pathname }} />
  }

  const requiredStep: Step = user.mustChangePassword ? 'password' : user.kvkkConsentRequired ? 'kvkk' : 'app'
  if (requiredStep !== step) {
    const target = { password: '/sifre-degistir', kvkk: '/kvkk', app: '/' }[requiredStep]
    return <Navigate to={target} replace />
  }
  return children
}
