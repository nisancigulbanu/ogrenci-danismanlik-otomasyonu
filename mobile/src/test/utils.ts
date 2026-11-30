import * as SecureStore from 'expo-secure-store'
import { REFRESH_TOKEN_KEY, resetClientForTests } from '../api/client'
import type { AuthResponse, UserInfo } from '../api/types'
import { API_URL } from '../config'

/** Yanıt: durum kodu ve gövde; network: true ise ağ hatası (fetch reddedilir). */
export type MockResult = { status: number; body?: unknown } | { network: true }
type Handler = (request: { body: unknown; headers: Record<string, string> }) => MockResult | Promise<MockResult>

export interface RecordedCall {
  key: string
  /** Sorgu dizesi ("?view=All&page=2...") */
  search: string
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
    calls.push({ key, search: url.search, headers, body })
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
    userName: '220201034@ogr.selcuk.edu.tr',
    displayName: 'Mehmet Yılmaz',
    roles: ['Student'],
    studentId: 1,
    advisorId: null,
    departmentId: null,
    kvkkConsentRequired: false,
    ...overrides,
    // Ayrıca verilmezse geçilebilecek roller aktif rolden ibarettir (yalnızca bölüm başkanında ikidir)
    availableRoles: overrides.availableRoles ?? overrides.roles ?? ['Student'],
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

/** Yükleme (XMLHttpRequest) çağrısı: adres, başlıklar ve gönderilen FormData. */
export interface UploadCall {
  method: string
  url: string
  headers: Record<string, string>
  body: FormData
}

/** Yükleme yanıtı: durum + gövde, "network" (bağlantı hatası) veya "hang" (yanıt gelmez; iptal testleri için). */
export type UploadResult = { status: number; body?: unknown } | 'network' | 'hang'

/**
 * XMLHttpRequest'i sahteler (apiUpload). Her gönderimde respond çağrılır; ilerleme olarak önce %50, yanıtta %100
 * bildirilir. Dönen dizi yapılan yüklemeleri içerir.
 */
export function mockUpload(respond: (call: UploadCall) => UploadResult): UploadCall[] {
  const calls: UploadCall[] = []
  class FakeXhr {
    upload: { onprogress: ((e: { lengthComputable: boolean; loaded: number; total: number }) => void) | null } = { onprogress: null }
    status = 0
    responseText = ''
    timeout = 0
    onload: (() => void) | null = null
    onerror: (() => void) | null = null
    onabort: (() => void) | null = null
    ontimeout: (() => void) | null = null
    private method = ''
    private url = ''
    private headers: Record<string, string> = {}
    private done = false
    open(method: string, url: string) {
      this.method = method
      this.url = url
    }
    setRequestHeader(name: string, value: string) {
      this.headers[name] = value
    }
    abort() {
      if (this.done) return
      this.done = true
      this.onabort?.()
    }
    send(body: FormData) {
      const call = { method: this.method, url: this.url, headers: this.headers, body }
      calls.push(call)
      const result = respond(call)
      this.upload.onprogress?.({ lengthComputable: true, loaded: 50, total: 100 })
      if (result === 'hang') return
      setTimeout(() => {
        if (this.done) return
        this.done = true
        if (result === 'network') {
          this.onerror?.()
          return
        }
        this.upload.onprogress?.({ lengthComputable: true, loaded: 100, total: 100 })
        this.status = result.status
        this.responseText = result.body === undefined ? '' : JSON.stringify(result.body)
        this.onload?.()
      }, 0)
    }
  }
  global.XMLHttpRequest = FakeXhr as unknown as typeof XMLHttpRequest
  return calls
}

/** FormData'nın alanları (React Native FormData: getParts). Dosya alanı { uri, name, type } olarak döner. */
export function formFields(form: FormData): Record<string, unknown> {
  const parts = (form as unknown as { getParts: () => { fieldName: string; string?: string; uri?: string; name?: string; type?: string }[] }).getParts()
  return Object.fromEntries(
    parts.map((p) => [p.fieldName, p.uri !== undefined ? { uri: p.uri, name: p.name, type: p.type } : p.string]),
  )
}
