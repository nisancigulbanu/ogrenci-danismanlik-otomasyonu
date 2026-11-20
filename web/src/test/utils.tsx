import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { vi } from 'vitest'
import { resetClientForTests } from '../api/client'
import type { AdvisorDashboard, AuthResponse, UserInfo } from '../api/types'
import { App } from '../App'
import { AuthProvider } from '../auth/AuthContext'

type Handler = (request: { body: unknown; headers: Record<string, string>; query: URLSearchParams }) => {
  status: number
  body?: unknown
}

/** Her testte tanımlanmasına gerek olmayan istekler (üst bardaki dönem rozeti). Test kendi yanıtını verebilir. */
const defaultHandlers: Record<string, Handler> = {
  'GET /api/terms/current': () => ({ status: 204 }),
}

/**
 * fetch'i sahteler. Anahtar "METHOD /yol" biçimindedir (sorgu parametreleri hariç; handler'a "query" olarak verilir).
 * Eşleşmeyen istek testi hata ile durdurur. Dönen dizi yapılan çağrıları içerir.
 */
export function mockFetch(handlers: Record<string, Handler>) {
  const calls: { key: string; headers: Record<string, string>; query: URLSearchParams }[] = []
  const allHandlers = { ...defaultHandlers, ...handlers }
  vi.stubGlobal(
    'fetch',
    vi.fn(async (input: string, init: RequestInit = {}) => {
      const url = new URL(input, 'http://localhost')
      const key = `${init.method ?? 'GET'} ${url.pathname}`
      const headers = (init.headers ?? {}) as Record<string, string>
      calls.push({ key, headers, query: url.searchParams })
      const handler = allHandlers[key]
      if (!handler) {
        throw new Error(`Beklenmeyen istek: ${key}`)
      }
      const result = handler({ body: init.body ? JSON.parse(String(init.body)) : undefined, headers, query: url.searchParams })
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

/** Boş danışman paneli: danışmanı ana sayfaya ("/panel") yönlendiren testlerde kullanılır. */
export const emptyAdvisorDashboard: AdvisorDashboard = {
  advisorFirstName: 'Ayşe',
  today: '2026-11-20',
  studentCount: 0,
  minClassYear: null,
  maxClassYear: null,
  attentionCount: 0,
  attentionAlertTypes: [],
  followUpCount: 0,
  overdueFollowUpCount: 0,
  attentionStudents: [],
  plannedCount: 0,
  plannedMeetings: [],
  pendingRequestCount: 0,
  oldestPendingCreatedAt: null,
  pendingRequests: [],
  upcomingCount: 0,
  nextSevenDaysCount: 0,
  upcomingAppointments: [],
}

/** Danışman paneli isteğine boş yanıt. */
export const emptyDashboardHandler = {
  'GET /api/advisor/dashboard': () => ({ status: 200, body: emptyAdvisorDashboard }),
}
