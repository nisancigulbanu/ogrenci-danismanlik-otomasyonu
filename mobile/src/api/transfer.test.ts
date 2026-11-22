import { File } from 'expo-file-system'
import { mockFetch, mockUpload, ok, resetMobileState, session, storedRefreshToken, user, formFields } from '../test/utils'
import {
  ApiError,
  apiDownloadToCache,
  apiUpload,
  downloadErrorStatus,
  NetworkError,
  safeFileName,
  setSession,
  UploadAbortedError,
} from './client'
import { documentsApi } from './documents'

const download = File.downloadFileAsync as unknown as jest.Mock

const pdf = { uri: 'file:///cache/DocumentPicker/staj.pdf', name: 'staj.pdf', size: 1000, mimeType: 'application/pdf' }

async function signedIn(access = 'A1', refresh = 'R1') {
  resetMobileState()
  await setSession(session(user(), { access, refresh }))
}

describe('apiUpload (belge yükleme)', () => {
  it('sends the bearer token, never X-Auth-Client, the file as { uri, name, type } and reports progress', async () => {
    await signedIn()
    const uploads = mockUpload(() => ({ status: 201, body: { id: 9 } }))
    const progress: number[] = []

    const result = await documentsApi.upload(
      { file: pdf, type: 'Other', description: 'Staj sözleşmesi', replacesDocumentId: 4 },
      { onProgress: (p) => progress.push(p) },
    )

    expect(result).toEqual({ id: 9 })
    expect(uploads).toHaveLength(1)
    expect(uploads[0].url).toBe('http://10.0.2.2:5249/api/documents')
    expect(uploads[0].headers.Authorization).toBe('Bearer A1')
    expect(Object.keys(uploads[0].headers).map((h) => h.toLowerCase())).not.toContain('x-auth-client')
    expect(formFields(uploads[0].body)).toEqual({
      file: { uri: pdf.uri, name: 'staj.pdf', type: 'application/pdf' },
      type: 'Other',
      description: 'Staj sözleşmesi',
      replacesDocumentId: '4',
    })
    expect(progress).toEqual([50, 100])
  })

  it('refreshes once on 401 and retries with the new token', async () => {
    await signedIn('A-eski', 'R1')
    const fetches = mockFetch({ 'POST /api/auth/refresh': () => ok(session(user(), { access: 'A-yeni', refresh: 'R2' })) })
    const uploads = mockUpload((call) => (call.headers.Authorization === 'Bearer A-yeni' ? { status: 201, body: { id: 1 } } : { status: 401 }))

    await apiUpload('/api/documents', new FormData())

    expect(uploads.map((u) => u.headers.Authorization)).toEqual(['Bearer A-eski', 'Bearer A-yeni'])
    expect(fetches.filter((c) => c.key === 'POST /api/auth/refresh')).toHaveLength(1)
    expect(storedRefreshToken()).toBe('R2')
  })

  it('keeps the stored token when the connection drops', async () => {
    await signedIn('A1', 'R-kalsin')
    mockUpload(() => 'network')

    await expect(apiUpload('/api/documents', new FormData())).rejects.toBeInstanceOf(NetworkError)
    expect(storedRefreshToken()).toBe('R-kalsin')
  })

  it('shows the server’s Turkish message and supports cancelling', async () => {
    await signedIn()
    mockUpload(() => ({ status: 400, body: { detail: 'Dosya içeriği PDF değil.' } }))
    await expect(apiUpload('/api/documents', new FormData())).rejects.toEqual(new ApiError(400, 'Dosya içeriği PDF değil.'))

    mockUpload(() => 'hang')
    const controller = new AbortController()
    const pending = apiUpload('/api/documents', new FormData(), { signal: controller.signal })
    controller.abort()
    await expect(pending).rejects.toBeInstanceOf(UploadAbortedError)
  })
})

describe('apiDownloadToCache (belgeyi açma)', () => {
  beforeEach(() => download.mockReset())

  it('downloads with the bearer token into the cache folder under a safe name', async () => {
    await signedIn('A1')
    download.mockImplementation(async (_url: string, target: { uri: string }) => ({ uri: target.uri }))

    const uri = await apiDownloadToCache('/api/documents/5/file', '../../gizli/staj kabul.pdf')

    expect(uri).toBe('file:///cache/belgeler/staj kabul.pdf')
    const [url, , options] = download.mock.calls[0]
    expect(url).toBe('http://10.0.2.2:5249/api/documents/5/file')
    expect(options.headers.Authorization).toBe('Bearer A1')
    expect(options.idempotent).toBe(true)
  })

  it('refreshes once when the server answers 401', async () => {
    await signedIn('A-eski', 'R1')
    mockFetch({ 'POST /api/auth/refresh': () => ok(session(user(), { access: 'A-yeni', refresh: 'R2' })) })
    download.mockImplementation(async (_url: string, target: { uri: string }, options: { headers: Record<string, string> }) => {
      if (options.headers.Authorization !== 'Bearer A-yeni') throw new Error('Unable to download a file: response has status: 401')
      return { uri: target.uri }
    })

    await apiDownloadToCache('/api/documents/5/file', 'a.pdf')

    expect(download.mock.calls.map((c) => c[2].headers.Authorization)).toEqual(['Bearer A-eski', 'Bearer A-yeni'])
  })

  it('turns 404 into a Turkish message and a dropped connection into NetworkError (token kept)', async () => {
    await signedIn('A1', 'R-kalsin')
    download.mockRejectedValueOnce(new Error('Unable to download a file: HTTP 404'))
    await expect(apiDownloadToCache('/api/documents/5/file', 'a.pdf')).rejects.toEqual(new ApiError(404, 'Aradığınız kayıt bulunamadı.'))

    download.mockRejectedValueOnce(new Error('Unable to download a file: timeout'))
    await expect(apiDownloadToCache('/api/documents/5/file', 'a.pdf')).rejects.toBeInstanceOf(NetworkError)
    expect(storedRefreshToken()).toBe('R-kalsin')
  })
})

describe('yardımcılar', () => {
  it('reads the status code from expo-file-system errors', () => {
    expect(downloadErrorStatus(new Error('Unable to download a file: response has status: 401'))).toBe(401)
    expect(downloadErrorStatus(new Error('Unable to download a file: HTTP 403'))).toBe(403)
    expect(downloadErrorStatus(new Error('Unable to download a file: Failed to connect to /10.0.2.2:5249'))).toBeNull()
  })

  it('makes server file names safe for the local cache', () => {
    expect(safeFileName('../../etc/passwd')).toBe('passwd')
    expect(safeFileName('C:\\Users\\x\\Dilekçe (son).pdf')).toBe('Dilekçe _son_.pdf')
    expect(safeFileName('...')).toBe('belge')
    expect(safeFileName('.gizli.pdf')).toBe('gizli.pdf')
    const long = `${'a'.repeat(150)}.pdf`
    expect(safeFileName(long)).toHaveLength(100)
    expect(safeFileName(long).endsWith('.pdf')).toBe(true)
  })
})
