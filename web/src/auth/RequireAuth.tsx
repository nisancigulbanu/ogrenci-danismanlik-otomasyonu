import type { ReactNode } from 'react'
import { Navigate, useLocation } from 'react-router'
import { Spinner } from '../components/Spinner'
import { useAuth } from './useAuth'

type Step = 'kvkk' | 'app'

/**
 * Giriş gerektiren sayfaları korur: KVKK onayı gerekiyorsa yalnızca KVKK sayfası, sonra uygulama.
 * Şifre uygulamada tutulmadığı için şifre değiştirme adımı yoktur (doğrulama OBİS'te).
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

  const requiredStep: Step = user.kvkkConsentRequired ? 'kvkk' : 'app'
  if (requiredStep !== step) {
    return <Navigate to={requiredStep === 'kvkk' ? '/kvkk' : '/'} replace />
  }
  return children
}
