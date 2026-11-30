import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react'
import { authApi } from '../api/auth'
import { onSessionChange, refreshSession } from '../api/client'
import type { LoginRequest, Role, UserInfo } from '../api/types'
import { AuthContext, type AuthStatus } from './useAuth'

/**
 * Oturum durumunu tutar. Sayfa ilk açıldığında (veya yenilendiğinde) refresh cookie ile oturumu geri yüklemeyi dener.
 * Oturum herhangi bir yerde değişirse (yenileme, rol değişimi, KVKK onayı, oturum düşmesi) otomatik güncellenir.
 */
export function AuthProvider({ children }: { children: ReactNode }) {
  const [status, setStatus] = useState<AuthStatus>('loading')
  const [user, setUser] = useState<UserInfo | null>(null)

  useEffect(() => {
    const unsubscribe = onSessionChange((session) => {
      setUser(session?.user ?? null)
      setStatus(session ? 'authenticated' : 'anonymous')
    })
    void refreshSession()
    return unsubscribe
  }, [])

  const login = useCallback(async (request: LoginRequest) => (await authApi.login(request)).user, [])
  const logout = useCallback(() => authApi.logout(), [])
  const switchRole = useCallback(async (role: Role) => (await authApi.switchRole(role)).user, [])
  const hasRole = useCallback((role: Role) => user?.roles.includes(role) ?? false, [user])

  const value = useMemo(
    () => ({ status, user, login, logout, switchRole, hasRole }),
    [status, user, login, logout, switchRole, hasRole],
  )
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
