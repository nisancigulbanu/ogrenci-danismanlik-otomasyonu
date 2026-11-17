import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { vi } from 'vitest'
import { resetClientForTests } from '../api/client'
import type { AuthResponse, UserInfo } from '../api/types'
import { App } from '../App'
import { AuthProvider } from '../auth/AuthContext'

type Handler = (request: { body: unknown; headers: Record<string, string> }) => { status: number; body?: unknown }

/**
 * fetch'i sahteler. Anahtar "METHOD /yol" biçimindedir; eşleşmeyen istek testi hata ile durdurur.
 * Dönen fonksiyon, yapılan çağrıların listesini verir.
 */
export function mockFetch(handlers: Record<string, Handler>) {
  const calls: { key: string; headers: Record<string, string> }[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn(async (input: string, init: RequestInit = {}) => {
      const key = `${init.method ?? 'GET'} ${input}`
      const headers = (init.headers ?? {}) as Record<string, string>
      calls.push({ key, headers })
      const handler = handlers[key]
      if (!handler) {
        throw new Error(`Beklenmeyen istek: ${key}`)
      }
      const result = handler({ body: init.body ? JSON.parse(String(init.body)) : undefined, headers })
      return new Response(result.body === undefined ? null : JSON.stringify(result.body), {
        status: result.status,
        headers: { 'Content-Type': 'application/json' },
      })
    }),
  )
  return calls
}

export function user(overrides: Partial<UserInfo> = {}): UserInfo {
  return {
    id: 'u1',
    userName: 'ayse.kaya',
    displayName: 'Dr. Öğr. Üyesi Ayşe Kaya',
    roles: ['Advisor'],
    studentId: null,
    advisorId: 1,
    departmentId: null,
    mustChangePassword: false,
    kvkkConsentRequired: false,
    ...overrides,
  }
}

export function session(userInfo: UserInfo = user(), accessToken = 'access-1'): AuthResponse {
  return {
    accessToken,
    accessTokenExpiresAt: '2030-01-01T00:00:00Z',
    refreshToken: null,
    refreshTokenExpiresAt: '2030-01-08T00:00:00Z',
    user: userInfo,
  }
}

/** Uygulamayı verilen adreste, gerçek router ve oturum yönetimiyle çizer. */
export function renderApp(path: string) {
  resetClientForTests()
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={queryClient}>
      <MemoryRouter initialEntries={[path]}>
        <AuthProvider>
          <App />
        </AuthProvider>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}
