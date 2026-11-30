import { apiFetch, logoutSession, setSession } from './client'
import type { AuthResponse, KvkkNotice, LoginRequest } from './types'

/** Token döndüren işlemler oturumu da günceller (access token belleğe, yeni refresh token güvenli depoya). */
async function withSession(request: Promise<AuthResponse>): Promise<AuthResponse> {
  const session = await request
  await setSession(session)
  return session
}

export const authApi = {
  login: (request: LoginRequest) =>
    withSession(apiFetch<AuthResponse>('/api/auth/login', { method: 'POST', body: JSON.stringify(request) })),

  getKvkkNotice: () => apiFetch<KvkkNotice>('/api/kvkk/notice'),

  acceptKvkk: () => withSession(apiFetch<AuthResponse>('/api/kvkk/consent', { method: 'POST' })),

  logout: logoutSession,
}
