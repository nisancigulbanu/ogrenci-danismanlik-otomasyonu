import * as SecureStore from 'expo-secure-store'
import { API_URL, REQUEST_TIMEOUT_MS } from '../config'
import type { AuthResponse } from './types'

/**
 * Mobil API istemcisi (web'deki web/src/api/client.ts'in karşılığı).
 * - Access token yalnızca bellekte tutulur.
 * - Refresh token cihazın güvenli deposunda (expo-secure-store) tutulur; sunucuya istek gövdesinde gönderilir.
 *   "X-Auth-Client: web" başlığı GÖNDERİLMEZ: o başlık sunucuya refresh token'ı çerezde aramasını söyler (K-6).
 * - Bir istek 401 dönerse oturum bir kez yenilenir ve istek tekrarlanır; aynı anda gelen 401'ler tek yenilemeyi bekler.
 * - Yenileme sonucu ikiye ayrılır: sunucu token'ı açıkça reddettiyse (400/401) token silinir ve oturum kapanır;
 *   bağlantı sorununda (ağ hatası, zaman aşımı, 5xx) token korunur, kullanıcı çıkış yaptırılmaz.
 */

export const REFRESH_TOKEN_KEY = 'refreshToken'

const BASE_HEADERS: Record<string, string> = { Accept: 'application/json' }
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

/** Sunucuya ulaşılamadı (ağ yok, zaman aşımı) veya sunucu geçici hata verdi (5xx). */
export class NetworkError extends Error {
  constructor(message = 'Sunucuya bağlanılamadı. İnternet bağlantınızı kontrol edip tekrar deneyin.') {
    super(message)
    this.name = 'NetworkError'
  }
}

/** ok: yeni oturum alındı; rejected: sunucu token'ı reddetti (silindi); unreachable: bağlantı sorunu (token duruyor). */
export type RefreshResult = { status: 'ok'; session: AuthResponse } | { status: 'rejected' } | { status: 'unreachable' }

type SessionListener = (session: AuthResponse | null) => void

let accessToken: string | null = null
let refreshInFlight: Promise<RefreshResult> | null = null
const listeners = new Set<SessionListener>()

/** Oturum değiştiğinde (giriş, yenileme, oturum düşmesi) haber alınır. Dönüş: aboneliği iptal eden fonksiyon. */
export function onSessionChange(listener: SessionListener): () => void {
  listeners.add(listener)
  return () => listeners.delete(listener)
}

/**
 * Giriş, yenileme, şifre değişikliği veya KVKK onayı yeni token döndüğünde çağrılır: access token belleğe,
 * refresh token güvenli depoya yazılır. null: oturum kapandı, depo temizlenir.
 */
export async function setSession(session: AuthResponse | null): Promise<void> {
  accessToken = session?.accessToken ?? null
  if (session?.refreshToken) {
    await SecureStore.setItemAsync(REFRESH_TOKEN_KEY, session.refreshToken)
  } else if (session === null) {
    await SecureStore.deleteItemAsync(REFRESH_TOKEN_KEY)
  }
  listeners.forEach((listener) => listener(session))
}

/** Kayıtlı refresh token var mı (uygulama açılışında oturumu geri yüklemeyi denemek için). */
export async function hasStoredRefreshToken(): Promise<boolean> {
  return (await SecureStore.getItemAsync(REFRESH_TOKEN_KEY)) !== null
}

/** Oturumu yeniler. Aynı anda birden fazla çağrılırsa tek istek atılır, hepsi aynı sonucu bekler (token rotasyonu yarışı). */
export function refreshSession(): Promise<RefreshResult> {
  refreshInFlight ??= doRefresh().finally(() => {
    refreshInFlight = null
  })
  return refreshInFlight
}

async function doRefresh(): Promise<RefreshResult> {
  const refreshToken = await SecureStore.getItemAsync(REFRESH_TOKEN_KEY)
  if (!refreshToken) {
    await setSession(null)
    return { status: 'rejected' }
  }
  let response: Response
  try {
    response = await fetchWithTimeout(REFRESH_PATH, {
      method: 'POST',
      headers: { ...BASE_HEADERS, 'Content-Type': 'application/json' },
      body: JSON.stringify({ refreshToken }),
    })
  } catch {
    // Ağ hatası veya zaman aşımı: token geçersiz değil, yalnızca sunucuya ulaşılamadı
    return { status: 'unreachable' }
  }
  if (response.ok) {
    const session = (await response.json()) as AuthResponse
    await setSession(session)
    return { status: 'ok', session }
  }
  if (isRejection(response.status)) {
    await setSession(null)
    return { status: 'rejected' }
  }
  return { status: 'unreachable' }
}

/** Sunucunun token'ı açıkça reddettiği durumlar (geçersiz, süresi dolmuş, iptal edilmiş). 5xx ve diğerleri geçicidir. */
export function isRejection(status: number): boolean {
  return status === 400 || status === 401
}

export async function apiFetch<T>(path: string, init: RequestInit = {}, retryOnUnauthorized = true): Promise<T> {
  const headers: Record<string, string> = { ...BASE_HEADERS, ...(init.headers as Record<string, string> | undefined) }
  // FormData'da Content-Type'ı (sınır bilgisiyle) fetch kendisi koyar
  if (init.body !== undefined && !(init.body instanceof FormData)) {
    headers['Content-Type'] = 'application/json'
  }
  if (accessToken) {
    headers.Authorization = `Bearer ${accessToken}`
  }

  let response: Response
  try {
    response = await fetchWithTimeout(path, { ...init, headers })
  } catch {
    throw new NetworkError()
  }

  // Süresi dolmuş access token: bir kez yenile ve tekrar dene (giriş/yenileme isteklerinin kendisi hariç)
  if (response.status === 401 && retryOnUnauthorized && path !== REFRESH_PATH && path !== LOGIN_PATH) {
    const result = await refreshSession()
    if (result.status === 'ok') {
      return apiFetch<T>(path, init, false)
    }
    if (result.status === 'unreachable') {
      throw new NetworkError()
    }
  }

  if (response.status >= 500) {
    throw new NetworkError('Sunucuda geçici bir sorun oluştu. Lütfen biraz sonra tekrar deneyin.')
  }
  if (!response.ok) {
    throw await toApiError(response)
  }
  if (response.status === 204) {
    return undefined as T
  }
  return (await response.json()) as T
}

/** Kayıtlı refresh token'ı gövdede göndererek sunucudaki oturumu kapatır (en iyi çaba); yerel oturum her durumda silinir. */
export async function logoutSession(): Promise<void> {
  try {
    const refreshToken = await SecureStore.getItemAsync(REFRESH_TOKEN_KEY)
    if (refreshToken) {
      await apiFetch<void>('/api/auth/logout', { method: 'POST', body: JSON.stringify({ refreshToken }) }, false)
    }
  } catch {
    // Sunucuya ulaşılamasa da cihazdaki oturum kapatılır
  } finally {
    await setSession(null)
  }
}

async function fetchWithTimeout(path: string, init: RequestInit): Promise<Response> {
  const controller = new AbortController()
  const timer = setTimeout(() => controller.abort(), REQUEST_TIMEOUT_MS)
  try {
    return await fetch(`${API_URL}${path}`, { ...init, signal: controller.signal })
  } finally {
    clearTimeout(timer)
  }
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
  return 'İşlem tamamlanamadı. Lütfen tekrar deneyin.'
}

/** Yalnızca testlerde: modül durumunu sıfırlar. */
export function resetClientForTests(): void {
  accessToken = null
  refreshInFlight = null
  listeners.clear()
}

/** Yalnızca testlerde: bellekteki access token (SecureStore'a yazılmadığını doğrulamak için). */
export function currentAccessTokenForTests(): string | null {
  return accessToken
}
