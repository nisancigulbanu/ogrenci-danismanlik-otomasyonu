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
  // FormData'da Content-Type'ı tarayıcı sınır (boundary) bilgisiyle kendisi koyar
  if (init.body !== undefined && !(init.body instanceof FormData)) {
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

/**
 * Dosyayı yetkili istekle indirir. Access token yalnızca bellekte olduğu için düz bir bağlantı (<a href>) kullanılamaz;
 * dosya Blob olarak alınır, "İndir" kaydeder, "Görüntüle" yeni sekmede açar.
 */
export async function apiDownload(path: string, retryOnUnauthorized = true): Promise<Blob> {
  const headers: Record<string, string> = { 'X-Auth-Client': 'web' }
  if (accessToken) {
    headers.Authorization = `Bearer ${accessToken}`
  }
  const response = await fetch(path, { headers, credentials: 'same-origin' })
  if (response.status === 401 && retryOnUnauthorized && (await refreshSession())) {
    return apiDownload(path, false)
  }
  if (!response.ok) {
    throw await toApiError(response)
  }
  return response.blob()
}

export interface UploadOptions {
  /** Yükleme ilerlemesi, 0–100. */
  onProgress?: (percent: number) => void
  /** İptal (dosya satırındaki X). */
  signal?: AbortSignal
}

/** Yükleme iptal edildi; kullanıcıya hata olarak gösterilmez. */
export class UploadAbortedError extends Error {
  constructor() {
    super('Yükleme iptal edildi.')
    this.name = 'UploadAbortedError'
  }
}

/**
 * Dosya yükleme. fetch yükleme ilerlemesini bildirmediği için XMLHttpRequest kullanılır (tasarımdaki ilerleme çubuğu).
 * apiFetch ile aynı kurallar: 401'de oturum bir kez yenilenip istek tekrarlanır; hata Türkçe ApiError olur.
 */
export async function apiUpload<T>(path: string, body: FormData, options: UploadOptions = {}, retryOnUnauthorized = true): Promise<T> {
  const result = await new Promise<{ status: number; text: string }>((resolve, reject) => {
    const xhr = new XMLHttpRequest()
    xhr.open('POST', path)
    xhr.withCredentials = true
    for (const [name, value] of Object.entries(CLIENT_HEADERS)) {
      xhr.setRequestHeader(name, value)
    }
    if (accessToken) {
      xhr.setRequestHeader('Authorization', `Bearer ${accessToken}`)
    }
    xhr.upload.onprogress = (event) => {
      if (event.lengthComputable) {
        options.onProgress?.(Math.round((event.loaded / event.total) * 100))
      }
    }
    xhr.onload = () => resolve({ status: xhr.status, text: xhr.responseText })
    xhr.onerror = () => reject(new ApiError(0, 'Sunucuya ulaşılamadı. Bağlantınızı kontrol edip tekrar deneyin.'))
    xhr.onabort = () => reject(new UploadAbortedError())
    if (options.signal) {
      if (options.signal.aborted) {
        reject(new UploadAbortedError())
        return
      }
      options.signal.addEventListener('abort', () => xhr.abort(), { once: true })
    }
    xhr.send(body)
  })

  if (result.status === 401 && retryOnUnauthorized && (await refreshSession())) {
    return apiUpload<T>(path, body, options, false)
  }
  const response = new Response(result.text || null, { status: result.status, headers: { 'Content-Type': 'application/json' } })
  if (!response.ok) {
    throw await toApiError(response)
  }
  return (await response.json()) as T
}

async function toApiError(response: Response): Promise<ApiError> {
  try {
    const problem = (await response.json()) as { title?: string; detail?: string; code?: string; errors?: unknown }
    // ASP.NET'in kendi doğrulama yanıtında "errors" alan → dizi biçimindedir; yalnızca bizim alan → metin biçimimiz alınır
    const fieldErrors =
      problem.errors && typeof problem.errors === 'object' && Object.values(problem.errors).every((v) => typeof v === 'string')
        ? (problem.errors as Record<string, string>)
        : undefined
    return new ApiError(response.status, problem.detail ?? problem.title ?? defaultMessage(response.status), problem.code, fieldErrors)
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
