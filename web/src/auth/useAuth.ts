import { createContext, useContext } from 'react'
import type { LoginRequest, Role, UserInfo } from '../api/types'

export type AuthStatus = 'loading' | 'anonymous' | 'authenticated'

export interface AuthContextValue {
  status: AuthStatus
  user: UserInfo | null
  login: (request: LoginRequest) => Promise<UserInfo>
  logout: () => Promise<void>
  /** Birden çok rolü olan kullanıcı (bölüm başkanı) aktif görünümü değiştirir; yeni kullanıcı bilgisi döner. */
  switchRole: (role: Role) => Promise<UserInfo>
  hasRole: (role: Role) => boolean
}

export const AuthContext = createContext<AuthContextValue | null>(null)

export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext)
  if (!context) {
    throw new Error('useAuth, AuthProvider içinde kullanılmalıdır.')
  }
  return context
}
