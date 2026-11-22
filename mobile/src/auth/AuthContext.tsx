import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react'
import { authApi } from '../api/auth'
import { hasStoredRefreshToken, onSessionChange, refreshSession } from '../api/client'
import type { LoginRequest, UserInfo } from '../api/types'

/**
 * loading: açılışta kayıtlı oturum kontrol ediliyor; anonymous: giriş gerekli; authenticated: oturum açık;
 * unreachable: kayıtlı oturum var ama sunucuya ulaşılamadı (token korunur, "Tekrar dene" gösterilir).
 */
export type AuthStatus = 'loading' | 'anonymous' | 'authenticated' | 'unreachable'

interface AuthContextValue {
  status: AuthStatus
  user: UserInfo | null
  login: (request: LoginRequest) => Promise<UserInfo>
  logout: () => Promise<void>
  /** Açılıştaki yenilemeyi tekrar dener (bağlantı sorunu ekranındaki "Tekrar dene"). */
  retry: () => Promise<void>
}

const AuthContext = createContext<AuthContextValue | null>(null)

export function useAuth(): AuthContextValue {
  const value = useContext(AuthContext)
  if (!value) throw new Error('useAuth, AuthProvider içinde kullanılmalı.')
  return value
}

/**
 * Oturum durumunu tutar. Uygulama açılınca güvenli depodaki refresh token ile oturumu geri yüklemeyi dener.
 * Oturum herhangi bir yerde değişirse (yenileme, şifre değişikliği, KVKK onayı, oturum düşmesi) otomatik güncellenir.
 */
export function AuthProvider({ children }: { children: ReactNode }) {
  const [status, setStatus] = useState<AuthStatus>('loading')
  const [user, setUser] = useState<UserInfo | null>(null)

  const restore = useCallback(async () => {
    if (!(await hasStoredRefreshToken())) {
      setStatus('anonymous')
      return
    }
    const result = await refreshSession()
    // ok ve rejected durumlarında durumu oturum dinleyicisi günceller
    if (result.status === 'unreachable') {
      setStatus('unreachable')
    }
  }, [])

  useEffect(() => {
    const unsubscribe = onSessionChange((session) => {
      setUser(session?.user ?? null)
      setStatus(session ? 'authenticated' : 'anonymous')
    })
    // Dış sistemle (güvenli depo + sunucu) eşitleme; durum ancak await'ten sonra değişir
    // oxlint-disable-next-line react/set-state-in-effect
    void restore()
    return unsubscribe
  }, [restore])

  const retry = useCallback(async () => {
    setStatus('loading')
    await restore()
  }, [restore])

  const login = useCallback(async (request: LoginRequest) => (await authApi.login(request)).user, [])
  const logout = useCallback(() => authApi.logout(), [])

  const value = useMemo(() => ({ status, user, login, logout, retry }), [status, user, login, logout, retry])
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
