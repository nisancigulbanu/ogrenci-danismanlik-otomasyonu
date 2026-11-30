import { Directory, File, Paths } from 'expo-file-system'
import * as SecureStore from 'expo-secure-store'
import { API_URL, REQUEST_TIMEOUT_MS, TRANSFER_TIMEOUT_MS } from '../config'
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
  /** Uzun formlarda alan bazında hatalar (JSON alan adı → Türkçe mesaj, ör. "mother.isAlive"). */
  readonly fieldErrors?: Record<string, string>

  constructor(status: number, message: string, code?: string, fieldErrors?: Record<string, string>) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.code = code
    this.fieldErrors = fieldErrors
  }
}

/** Sunucuya ulaşılamadı (ağ yok, zaman aşımı) veya sunucu geçici hata verdi (5xx). */
export class NetworkError extends Error {
  constructor(message = 'Sunucuya bağlanılamadı. İnternet bağlantınızı kontrol edip tekrar deneyin.') {
    super(message)
    this.name = 'NetworkError'
  }
}

/** Kullanıcı yüklemeyi iptal etti (hata mesajı gösterilmez). */
export class UploadAbortedError extends Error {
  constructor() {
    super('Yükleme iptal edildi.')
    this.name = 'UploadAbortedError'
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

export interface UploadOptions {
  /** Yükleme yüzdesi (0–100) */
  onProgress?: (percent: number) => void
  signal?: AbortSignal
  /** Varsayılan POST; fotoğraf gibi "yerine koy" işlemleri PUT kullanır (5.6). */
  method?: 'POST' | 'PUT'
}

/**
 * Çok parçalı (multipart) yükleme. fetch yükleme ilerlemesi vermediği için XMLHttpRequest kullanılır. Kurallar
 * apiFetch ile aynıdır: Bearer token, X-Auth-Client yok, 401'de bir kez yenileme, bağlantı sorununda token korunur.
 * Dosya FormData'ya React Native biçiminde eklenir: { uri, name, type }.
 */
export async function apiUpload<T>(path: string, form: FormData, options: UploadOptions = {}, retryOnUnauthorized = true): Promise<T> {
  const result = await new Promise<{ status: number; text: string }>((resolve, reject) => {
    if (options.signal?.aborted) {
      reject(new UploadAbortedError())
      return
    }
    const xhr = new XMLHttpRequest()
    xhr.open(options.method ?? 'POST', `${API_URL}${path}`)
    for (const [name, value] of Object.entries(BASE_HEADERS)) {
      xhr.setRequestHeader(name, value)
    }
    if (accessToken) {
      xhr.setRequestHeader('Authorization', `Bearer ${accessToken}`)
    }
    xhr.timeout = TRANSFER_TIMEOUT_MS
    xhr.upload.onprogress = (event) => {
      if (event.lengthComputable && event.total > 0) {
        options.onProgress?.(Math.round((event.loaded / event.total) * 100))
      }
    }
    xhr.onload = () => resolve({ status: xhr.status, text: xhr.responseText })
    xhr.onerror = () => reject(new NetworkError())
    xhr.ontimeout = () => reject(new NetworkError())
    xhr.onabort = () => reject(new UploadAbortedError())
    options.signal?.addEventListener('abort', () => xhr.abort(), { once: true })
    xhr.send(form)
  })

  if (result.status === 401 && retryOnUnauthorized) {
    const refresh = await refreshSession()
    if (refresh.status === 'ok') {
      return apiUpload<T>(path, form, options, false)
    }
    if (refresh.status === 'unreachable') {
      throw new NetworkError()
    }
  }
  if (result.status >= 500) {
    throw new NetworkError('Sunucuda geçici bir sorun oluştu. Lütfen biraz sonra tekrar deneyin.')
  }
  if (result.status < 200 || result.status >= 300) {
    throw problemToApiError(result.status, result.text)
  }
  return JSON.parse(result.text) as T
}

/**
 * Dosyayı Bearer token'la indirip uygulamanın önbellek klasörüne yazar; yerel dosya adresini döner.
 * Ad sunucudan gelse de temizlenir (klasör dışına yazılamaz). 401'de oturum bir kez yenilenir.
 */
export async function apiDownloadToCache(path: string, fileName: string, retryOnUnauthorized = true): Promise<string> {
  const folder = new Directory(Paths.cache, 'belgeler')
  folder.create({ idempotent: true, intermediates: true })
  const target = new File(folder, safeFileName(fileName))
  const headers: Record<string, string> = { ...BASE_HEADERS, Accept: '*/*' }
  if (accessToken) {
    headers.Authorization = `Bearer ${accessToken}`
  }
  const controller = new AbortController()
  const timer = setTimeout(() => controller.abort(), TRANSFER_TIMEOUT_MS)
  try {
    const file = await File.downloadFileAsync(`${API_URL}${path}`, target, { headers, idempotent: true, signal: controller.signal })
    return file.uri
  } catch (error) {
    const status = downloadErrorStatus(error)
    if (status === 401 && retryOnUnauthorized) {
      const refresh = await refreshSession()
      if (refresh.status === 'ok') {
        return apiDownloadToCache(path, fileName, false)
      }
      if (refresh.status === 'unreachable') {
        throw new NetworkError()
      }
    }
    if (status === null || status >= 500) {
      throw new NetworkError()
    }
    throw new ApiError(status, defaultMessage(status))
  } finally {
    clearTimeout(timer)
  }
}

/**
 * expo-file-system başarısız HTTP yanıtında durum kodunu yalnızca mesajda verir
 * (Android: "Unable to download a file: response has status: 401" veya "... HTTP 404"). Kod yoksa null (ağ hatası).
 */
export function downloadErrorStatus(error: unknown): number | null {
  const message = error instanceof Error ? error.message : String(error)
  const match = /(?:status:?|HTTP)\s*(\d{3})\b/.exec(message)
  return match ? Number(match[1]) : null
}

/** Sunucudan gelen dosya adını güvenli yerel ada çevirir: klasör ayırıcıları ve özel karakterler atılır, uzantı korunur. */
export function safeFileName(name: string): string {
  const base = name.split(/[/\\]/).pop() ?? ''
  const cleaned = base
    .replace(/[^\p{L}\p{N}._ -]/gu, '_')
    .replace(/^[.\s]+/, '')
    .trim()
  if (cleaned === '' || /^[._-]*$/.test(cleaned)) return 'belge'
  if (cleaned.length <= 100) return cleaned
  const dot = cleaned.lastIndexOf('.')
  const extension = dot > 0 && cleaned.length - dot <= 6 ? cleaned.slice(dot) : ''
  return cleaned.slice(0, 100 - extension.length) + extension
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
  let text = ''
  try {
    text = await response.text()
  } catch {
    // gövde okunamadı: genel mesaj
  }
  return problemToApiError(response.status, text)
}

/** Sunucunun ProblemDetails gövdesinden Türkçe mesaj; gövde yoksa genel mesaj. */
function problemToApiError(status: number, text: string): ApiError {
  try {
    const problem = JSON.parse(text) as { title?: string; detail?: string; code?: string; errors?: unknown }
    // ASP.NET'in kendi doğrulama yanıtında "errors" alan → dizi biçimindedir; yalnızca bizim alan → metin biçimimiz alınır
    const fieldErrors =
      problem.errors && typeof problem.errors === 'object' && Object.values(problem.errors).every((v) => typeof v === 'string')
        ? (problem.errors as Record<string, string>)
        : undefined
    return new ApiError(status, problem.detail ?? problem.title ?? defaultMessage(status), problem.code, fieldErrors)
  } catch {
    return new ApiError(status, defaultMessage(status))
  }
}

function defaultMessage(status: number): string {
  if (status === 401) return 'Oturumunuz sona erdi. Lütfen yeniden giriş yapın.'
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
