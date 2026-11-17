import type { AuthResponse } from './types'

/**
 * API istemcisi.
 * - Access token yalnızca bellekte tutulur (sayfa yenilenince kaybolur, refresh cookie ile geri alınır).
 * - Refresh token httpOnly cookie'dedir; JavaScript onu hiç görmez.
 * - Bir istek 401 dönerse oturum bir kez yenilenir ve istek tekrarlanır.
 * - Aynı anda birden fazla istek 401 alırsa hepsi TEK bir yenileme işlemini bekler.
 */

/** Web istemcisi olduğumuzu bildirir: sunucu refresh token'ı cookie'de taşır. CSRF koruması için de gereklidir. */
const CLIENT_HEADERS: Record<string, string> = {
  'X-Auth-Client': 'web',
  Accept: 'application/json',
}

const REFRESH_PATH = '/api/auth/refresh'
const LOGIN_PATH = '/api/auth/login'

/** Sunucunun döndüğü hata (ProblemDetails). message kullanıcıya gösterilebilecek Türkçe metindir. */
export class ApiError extends Error {
  readonly status: number
  readonly code?: string

  constructor(status: number, message: string, code?: string) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.code = code
  }
}

type SessionListener = (session: AuthResponse | null) => void

let accessToken: string | null = null
let refreshInFlight: Promise<AuthResponse | null> | null = null
const listeners = new Set<SessionListener>()

/** Oturum değiştiğinde (giriş, yenileme, oturum düşmesi) haber alınır. Dönüş: aboneliği iptal eden fonksiyon. */
export function onSessionChange(listener: SessionListener): () => void {
  listeners.add(listener)
  return () => listeners.delete(listener)
}

/** Giriş, şifre değiştirme veya KVKK onayı yeni token döndüğünde çağrılır. */
export function setSession(session: AuthResponse | null): void {
  accessToken = session?.accessToken ?? null
  listeners.forEach((listener) => listener(session))
}

/**
 * Refresh cookie ile oturumu yeniler. Aynı anda birden fazla çağrılırsa tek istek atılır,
 * hepsi aynı sonucu bekler (yarış durumunda token rotasyonu sırasında oturumun düşmesini engeller).
 */
export function refreshSession(): Promise<AuthResponse | null> {
  refreshInFlight ??= doRefresh().finally(() => {
    refreshInFlight = null
  })
  return refreshInFlight
}

async function doRefresh(): Promise<AuthResponse | null> {
  try {
    const response = await fetch(REFRESH_PATH, { method: 'POST', headers: CLIENT_HEADERS, credentials: 'same-origin' })
    const session = response.ok ? ((await response.json()) as AuthResponse) : null
    setSession(session)
    return session
  } catch {
    setSession(null)
    return null
  }
}

export async function apiFetch<T>(path: string, init: RequestInit = {}, retryOnUnauthorized = true): Promise<T> {
  const headers: Record<string, string> = { ...CLIENT_HEADERS, ...(init.headers as Record<string, string> | undefined) }
  if (init.body !== undefined) {
    headers['Content-Type'] = 'application/json'
  }
  if (accessToken) {
    headers.Authorization = `Bearer ${accessToken}`
  }

  const response = await fetch(path, { ...init, headers, credentials: 'same-origin' })

  // Süresi dolmuş access token: bir kez yenile ve tekrar dene (giriş/yenileme isteklerinin kendisi hariç)
  if (response.status === 401 && retryOnUnauthorized && path !== REFRESH_PATH && path !== LOGIN_PATH) {
    const session = await refreshSession()
    if (session) {
      return apiFetch<T>(path, init, false)
    }
  }

  if (!response.ok) {
    throw await toApiError(response)
  }
  if (response.status === 204) {
    return undefined as T
  }
  return (await response.json()) as T
}

async function toApiError(response: Response): Promise<ApiError> {
  try {
    const problem = (await response.json()) as { title?: string; detail?: string; code?: string }
    return new ApiError(response.status, problem.detail ?? problem.title ?? defaultMessage(response.status), problem.code)
  } catch {
    return new ApiError(response.status, defaultMessage(response.status))
  }
}

function defaultMessage(status: number): string {
  if (status === 403) return 'Bu işlem için yetkiniz yok.'
  if (status === 404) return 'Aradığınız kayıt bulunamadı.'
  if (status >= 500) return 'Sunucuda bir hata oluştu. Lütfen daha sonra tekrar deneyin.'
  return 'İstek tamamlanamadı.'
}

/** Yalnızca testler için: modül durumunu sıfırlar. */
export function resetClientForTests(): void {
  accessToken = null
  refreshInFlight = null
  listeners.clear()
}
