import { apiFetch, logoutSession, setSession } from './client'
import type { AuthResponse, KvkkDocuments, KvkkNotice, LoginRequest } from './types'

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

  /** Tüm KVKK metinleri ve role göre onay maddeleri (9.3). */
  getKvkkDocuments: () => apiFetch<KvkkDocuments>('/api/kvkk/documents'),

  /** Rolün tüm maddeleri gönderilmeli (rıza vermeden sisteme girilmez, 9.3). */
  acceptKvkk: (acceptedItems: string[]) =>
    withSession(apiFetch<AuthResponse>('/api/kvkk/consent', { method: 'POST', body: JSON.stringify({ acceptedItems }) })),

  logout: logoutSession,
}
