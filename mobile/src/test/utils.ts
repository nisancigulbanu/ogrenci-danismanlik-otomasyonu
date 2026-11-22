import * as SecureStore from 'expo-secure-store'
import { REFRESH_TOKEN_KEY, resetClientForTests } from '../api/client'
import type { AuthResponse, UserInfo } from '../api/types'
import { API_URL } from '../config'

/** Yanıt: durum kodu ve gövde; network: true ise ağ hatası (fetch reddedilir). */
export type MockResult = { status: number; body?: unknown } | { network: true }
type Handler = (request: { body: unknown; headers: Record<string, string> }) => MockResult | Promise<MockResult>

export interface RecordedCall {
  key: string
  headers: Record<string, string>
  body: unknown
}

/**
 * fetch'i sahteler (web'deki test/utils mockFetch'in karşılığı). Anahtar "METHOD /yol" (sorgu hariç).
 * Eşleşmeyen istek testi hata ile durdurur. Dönen dizi yapılan çağrıları içerir.
 */
export function mockFetch(handlers: Record<string, Handler>): RecordedCall[] {
  const calls: RecordedCall[] = []
  global.fetch = jest.fn(async (input: string, init: RequestInit = {}) => {
    const url = new URL(input)
    expect(`${url.protocol}//${url.host}`).toBe(API_URL)
    const key = `${init.method ?? 'GET'} ${url.pathname}`
    const headers = (init.headers ?? {}) as Record<string, string>
    const body = typeof init.body === 'string' ? JSON.parse(init.body) : undefined
    calls.push({ key, headers, body })
    const handler = handlers[key]
    if (!handler) {
      throw new Error(`Beklenmeyen istek: ${key}`)
    }
    const result = await handler({ body, headers })
    if ('network' in result) {
      throw new TypeError('Network request failed')
    }
    return new Response(result.body === undefined ? null : JSON.stringify(result.body), {
      status: result.status,
      headers: { 'Content-Type': 'application/json' },
    })
  }) as unknown as typeof fetch
  return calls
}

/** Güvenli deponun bellek içi içeriği (setup.ts'teki sahte). */
export const secureStore = (SecureStore as unknown as { __store: Map<string, string> }).__store

export function storedRefreshToken(): string | null {
  return secureStore.get(REFRESH_TOKEN_KEY) ?? null
}

/** Her testten önce: depo ve istemci durumu sıfırlanır. */
export function resetMobileState(refreshToken?: string): void {
  secureStore.clear()
  if (refreshToken) secureStore.set(REFRESH_TOKEN_KEY, refreshToken)
  resetClientForTests()
}

export function user(overrides: Partial<UserInfo> = {}): UserInfo {
  return {
    id: 'u1',
    userName: '220201034',
    displayName: 'Mehmet Yılmaz',
    roles: ['Student'],
    studentId: 1,
    advisorId: null,
    departmentId: null,
    mustChangePassword: false,
    kvkkConsentRequired: false,
    ...overrides,
  }
}

export function session(userInfo: UserInfo = user(), tokens: { access?: string; refresh?: string } = {}): AuthResponse {
  return {
    accessToken: tokens.access ?? 'access-1',
    accessTokenExpiresAt: '2030-01-01T00:00:00Z',
    refreshToken: tokens.refresh ?? 'refresh-2',
    refreshTokenExpiresAt: '2030-01-08T00:00:00Z',
    user: userInfo,
  }
}

export const ok = (body?: unknown): MockResult => ({ status: 200, body })
