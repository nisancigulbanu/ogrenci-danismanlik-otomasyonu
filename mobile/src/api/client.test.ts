import { mockFetch, ok, resetMobileState, session, storedRefreshToken } from '../test/utils'
import { authApi } from './auth'
import { apiFetch, currentAccessTokenForTests, NetworkError, refreshSession, setSession } from './client'

beforeEach(() => resetMobileState())

describe('token saklama', () => {
  it('keeps the access token in memory and the refresh token in secure storage after login', async () => {
    mockFetch({ 'POST /api/auth/login': () => ok(session(undefined, { access: 'A1', refresh: 'R1' })) })

    await authApi.login({ userName: '220201034', password: 'Demo123!', rememberMe: false })

    expect(currentAccessTokenForTests()).toBe('A1')
    expect(storedRefreshToken()).toBe('R1')
  })

  it('never sends the web client header and sends the refresh token in the body', async () => {
    resetMobileState('R0')
    const calls = mockFetch({ 'POST /api/auth/refresh': () => ok(session(undefined, { refresh: 'R1' })) })

    await refreshSession()

    expect(calls[0]!.headers['X-Auth-Client']).toBeUndefined()
    expect(calls[0]!.body).toEqual({ refreshToken: 'R0' })
    expect(storedRefreshToken()).toBe('R1')                  // rotasyon: yeni token saklandı
  })

  it('stores the new refresh token returned by KVKK consent and password change', async () => {
    resetMobileState('R0')
    await setSession(session(undefined, { access: 'A0', refresh: 'R0' }))
    mockFetch({
      'POST /api/kvkk/consent': () => ok(session(undefined, { access: 'A-kvkk', refresh: 'R-kvkk' })),
      'POST /api/auth/change-password': () => ok(session(undefined, { access: 'A-pw', refresh: 'R-pw' })),
    })

    await authApi.acceptKvkk()
    expect(storedRefreshToken()).toBe('R-kvkk')
    await authApi.changePassword('Eski123!', 'Yeni123!')
    expect(storedRefreshToken()).toBe('R-pw')
    expect(currentAccessTokenForTests()).toBe('A-pw')
  })

  it('logs out on the server with the stored token and clears the device', async () => {
    resetMobileState('R5')
    await setSession(session(undefined, { refresh: 'R5' }))
    const calls = mockFetch({ 'POST /api/auth/logout': () => ({ status: 204 }) })

    await authApi.logout()

    expect(calls.map((c) => c.key)).toEqual(['POST /api/auth/logout'])
    expect(calls[0]!.body).toEqual({ refreshToken: 'R5' })
    expect(storedRefreshToken()).toBeNull()
    expect(currentAccessTokenForTests()).toBeNull()
  })

  it('still clears the device when the server cannot be reached at logout', async () => {
    resetMobileState('R5')
    mockFetch({ 'POST /api/auth/logout': () => ({ network: true }) })

    await authApi.logout()

    expect(storedRefreshToken()).toBeNull()
  })
})

describe('401 ve yenileme', () => {
  it('refreshes once and retries the request', async () => {
    resetMobileState('R0')
    let first = true
    const calls = mockFetch({
      'GET /api/auth/me': () => {
        if (first) {
          first = false
          return { status: 401 }
        }
        return ok({ userName: 'x' })
      },
      'POST /api/auth/refresh': () => ok(session(undefined, { access: 'A2', refresh: 'R2' })),
    })

    await expect(apiFetch('/api/auth/me')).resolves.toEqual({ userName: 'x' })

    expect(calls.map((c) => c.key)).toEqual(['GET /api/auth/me', 'POST /api/auth/refresh', 'GET /api/auth/me'])
    expect(calls[2]!.headers.Authorization).toBe('Bearer A2')
  })

  it('shares one refresh between concurrent 401 responses', async () => {
    resetMobileState('R0')
    let refreshed = false
    const calls = mockFetch({
      'GET /api/a': () => (refreshed ? ok(1) : { status: 401 }),
      'GET /api/b': () => (refreshed ? ok(2) : { status: 401 }),
      'POST /api/auth/refresh': async () => {
        await new Promise((r) => setTimeout(r, 10))
        refreshed = true
        return ok(session())
      },
    })

    await expect(Promise.all([apiFetch('/api/a'), apiFetch('/api/b')])).resolves.toEqual([1, 2])

    expect(calls.filter((c) => c.key === 'POST /api/auth/refresh')).toHaveLength(1)
  })
})

describe('yenileme sonucu: açık ret ile bağlantı sorunu ayrımı', () => {
  it.each([401, 400])('deletes the stored token when the server rejects it (%i)', async (status) => {
    resetMobileState('R-eski')
    mockFetch({ 'POST /api/auth/refresh': () => ({ status, body: { title: 'Oturum geçersiz.' } }) })

    await expect(refreshSession()).resolves.toEqual({ status: 'rejected' })

    expect(storedRefreshToken()).toBeNull()
  })

  it('keeps the stored token on a network error', async () => {
    resetMobileState('R-kalsin')
    mockFetch({ 'POST /api/auth/refresh': () => ({ network: true }) })

    await expect(refreshSession()).resolves.toEqual({ status: 'unreachable' })

    expect(storedRefreshToken()).toBe('R-kalsin')
  })

  it.each([500, 503])('keeps the stored token on a server error (%i)', async (status) => {
    resetMobileState('R-kalsin')
    mockFetch({ 'POST /api/auth/refresh': () => ({ status }) })

    await expect(refreshSession()).resolves.toEqual({ status: 'unreachable' })

    expect(storedRefreshToken()).toBe('R-kalsin')
  })

  it('keeps the stored token when the request times out', async () => {
    jest.useFakeTimers()
    try {
      resetMobileState('R-kalsin')
      global.fetch = jest.fn(
        (_input: string, init: RequestInit = {}) =>
          new Promise<Response>((_resolve, reject) => {
            init.signal?.addEventListener('abort', () => reject(new Error('Aborted')))
          }),
      ) as unknown as typeof fetch

      const pending = refreshSession()
      await jest.advanceTimersByTimeAsync(15_000)

      await expect(pending).resolves.toEqual({ status: 'unreachable' })
      expect(storedRefreshToken()).toBe('R-kalsin')
    } finally {
      jest.useRealTimers()
    }
  })

  it('does not log the user out when refreshing during a request fails because of the connection', async () => {
    resetMobileState('R-kalsin')
    mockFetch({
      'GET /api/a': () => ({ status: 401 }),
      'POST /api/auth/refresh': () => ({ network: true }),
    })

    await expect(apiFetch('/api/a')).rejects.toBeInstanceOf(NetworkError)

    expect(storedRefreshToken()).toBe('R-kalsin')
  })
})

describe('hata mesajları', () => {
  it('turns ProblemDetails into a Turkish ApiError and network failures into NetworkError', async () => {
    mockFetch({
      'POST /api/auth/login': () => ({ status: 401, body: { title: 'Kullanıcı adı veya şifre hatalı.' } }),
      'GET /api/kvkk/notice': () => ({ network: true }),
    })

    await expect(authApi.login({ userName: 'x', password: 'y', rememberMe: false })).rejects.toThrow('Kullanıcı adı veya şifre hatalı.')
    await expect(authApi.getKvkkNotice()).rejects.toBeInstanceOf(NetworkError)
  })
})
