import { beforeEach, describe, expect, it } from 'vitest'
import { mockFetch, mockXhrUpload, session } from '../test/utils'
import { ApiError, apiFetch, apiUpload, resetClientForTests, setSession, UploadAbortedError } from './client'

describe('apiFetch', () => {
  beforeEach(() => resetClientForTests())

  it('sends web client header and bearer token', async () => {
    setSession(session())
    const calls = mockFetch({ 'GET /api/students': () => ({ status: 200, body: { ok: true } }) })

    await apiFetch('/api/students')

    expect(calls[0].headers['X-Auth-Client']).toBe('web')
    expect(calls[0].headers.Authorization).toBe('Bearer access-1')
  })

  it('refreshes only once when concurrent requests get 401', async () => {
    setSession(session(undefined, 'expired'))
    let refreshed = false
    const calls = mockFetch({
      'GET /api/students': ({ headers }) =>
        headers.Authorization === 'Bearer fresh' ? { status: 200, body: { ok: true } } : { status: 401 },
      'POST /api/auth/refresh': () => {
        refreshed = true
        return { status: 200, body: session(undefined, 'fresh') }
      },
    })

    const results = await Promise.all([apiFetch('/api/students'), apiFetch('/api/students'), apiFetch('/api/students')])

    expect(refreshed).toBe(true)
    expect(calls.filter((c) => c.key === 'POST /api/auth/refresh')).toHaveLength(1)
    expect(results).toEqual([{ ok: true }, { ok: true }, { ok: true }])
  })

  it('throws turkish error message and ends session when refresh fails', async () => {
    setSession(session(undefined, 'expired'))
    mockFetch({
      'GET /api/students': () => ({ status: 401, body: { title: 'Oturum gerekli' } }),
      'POST /api/auth/refresh': () => ({ status: 401, body: { title: 'Oturumunuzun süresi doldu.' } }),
    })

    const error = await apiFetch('/api/students').catch((e: unknown) => e)

    expect(error).toBeInstanceOf(ApiError)
    expect((error as ApiError).status).toBe(401)
  })

  it('reads code and detail from problem responses', async () => {
    mockFetch({
      'GET /api/students': () => ({
        status: 403,
        body: { title: 'Hesap kurulumu tamamlanmalı', detail: 'Devam etmek için şifrenizi değiştirmeniz gerekiyor.', code: 'password_change_required' },
      }),
    })

    const error = (await apiFetch('/api/students').catch((e: unknown) => e)) as ApiError

    expect(error.code).toBe('password_change_required')
    expect(error.message).toBe('Devam etmek için şifrenizi değiştirmeniz gerekiyor.')
  })
})

describe('apiUpload', () => {
  beforeEach(() => resetClientForTests())

  it('reports progress, sends headers and returns the created item', async () => {
    setSession(session())
    const uploads = mockXhrUpload(() => ({ status: 201, body: { id: 7 } }))
    const progress: number[] = []

    const result = await apiUpload<{ id: number }>('/api/documents', new FormData(), { onProgress: (p) => progress.push(p) })

    expect(result).toEqual({ id: 7 })
    expect(progress).toEqual([50, 100])
    expect(uploads[0]!.headers['X-Auth-Client']).toBe('web')
    expect(uploads[0]!.headers.Authorization).toBe('Bearer access-1')
  })

  it('refreshes the session once on 401 and retries', async () => {
    setSession(session(undefined, 'expired'))
    mockFetch({ 'POST /api/auth/refresh': () => ({ status: 200, body: session(undefined, 'fresh') }) })
    const uploads = mockXhrUpload(({ headers }) =>
      headers.Authorization === 'Bearer fresh' ? { status: 201, body: { id: 1 } } : { status: 401 },
    )

    await expect(apiUpload('/api/documents', new FormData())).resolves.toEqual({ id: 1 })
    expect(uploads.map((u) => u.headers.Authorization)).toEqual(['Bearer expired', 'Bearer fresh'])
  })

  it('turns server problems into Turkish errors and aborts on signal', async () => {
    setSession(session())
    mockXhrUpload(() => ({ status: 400, body: { title: 'Dosya en fazla 10 MB olabilir.' } }))
    await expect(apiUpload('/api/documents', new FormData())).rejects.toThrow('Dosya en fazla 10 MB olabilir.')

    mockXhrUpload(() => new Promise(() => {}))
    const controller = new AbortController()
    const pending = apiUpload('/api/documents', new FormData(), { signal: controller.signal })
    controller.abort()
    await expect(pending).rejects.toBeInstanceOf(UploadAbortedError)
  })
})
