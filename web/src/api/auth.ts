import { apiFetch, setSession } from './client'
import type { AuthResponse, KvkkDocuments, KvkkNotice, LoginRequest, Role } from './types'

/** Token döndüren işlemler oturumu da günceller (yeni access token + kullanıcı bilgisi). */
async function withSession(request: Promise<AuthResponse>): Promise<AuthResponse> {
  const session = await request
  setSession(session)
  return session
}

export const authApi = {
  login: (request: LoginRequest) =>
    withSession(apiFetch<AuthResponse>('/api/auth/login', { method: 'POST', body: JSON.stringify(request) })),

  /** Bölüm başkanı: danışman ↔ bölüm başkanı görünümü. Refresh token cookie'de gider, yenisi cookie'ye yazılır. */
  switchRole: (role: Role) =>
    withSession(apiFetch<AuthResponse>('/api/auth/switch-role', { method: 'POST', body: JSON.stringify({ role }) })),

  getKvkkNotice: () => apiFetch<KvkkNotice>('/api/kvkk/notice'),

  /** Tüm KVKK metinleri ve role göre onay maddeleri (giriş gerekmez). */
  getKvkkDocuments: () => apiFetch<KvkkDocuments>('/api/kvkk/documents'),

  /** Rolün tüm maddeleri gönderilmeli (rıza vermeden sisteme girilmez, 9.3). */
  acceptKvkk: (acceptedItems: string[]) =>
    withSession(apiFetch<AuthResponse>('/api/kvkk/consent', { method: 'POST', body: JSON.stringify({ acceptedItems }) })),

  async logout(): Promise<void> {
    try {
      await apiFetch<void>('/api/auth/logout', { method: 'POST' }, false)
    } finally {
      setSession(null)
    }
  },
}
