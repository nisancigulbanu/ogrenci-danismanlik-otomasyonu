import { fireEvent, renderRouter, screen, waitFor } from 'expo-router/testing-library'
import { advisorHomeHandlers, studentHomeHandlers } from './fixtures'
import { mockFetch, ok, resetMobileState, session, storedRefreshToken, user } from './utils'

const advisor = user({ userName: 'ayse.kaya@selcuk.edu.tr', displayName: 'Dr. Öğr. Üyesi Ayşe Kaya', roles: ['Advisor'], studentId: null, advisorId: 1 })
const deptAdmin = user({ userName: 'furkan.sari2@selcuk.edu.tr', displayName: 'Prof. Dr. Furkan Sarı', roles: ['DepartmentAdmin'], studentId: null, departmentId: 1 })
const doc = (title: string, body = 'Metin.') => ({ title, content: `# ${title}\n\n${body}` })
const kvkkDocuments = {
  version: '4.0',
  notice: doc('Aydınlatma metni', 'Verileriniz **yalnızca** danışmanlık için işlenir.\n\n- Madde bir'),
  explicitConsent: doc('Açık rıza metni'),
  staffConfidentiality: doc('Gizlilik taahhütnamesi'),
  cookies: doc('Çerez bilgilendirmesi'),
  studentItems: [
    { key: 'notice', kind: 'NoticeRead', label: 'Aydınlatma metnini okudum.' },
    { key: 'advisor-access', kind: 'AdvisorAccess', label: 'Danışmanım görebilir.' },
  ],
  staffItems: [{ key: 'notice', kind: 'NoticeRead', label: 'Aydınlatma metnini okudum.' }],
}

/** Uygulamayı gerçek rota klasörüyle çizer (src/app). */
const renderApp = (initialUrl = '/') => renderRouter('./src/app', { initialUrl })

describe('açılış ve oturum geri yükleme', () => {
  it('shows the login screen when nothing is stored', async () => {
    resetMobileState()
    mockFetch({})

    const app = await renderApp()

    expect(await screen.findByText('Danışmanlık Sistemi')).toBeTruthy()
    expect(app.getPathname()).toBe('/giris')
  })

  it('restores the stored session and opens the student tabs', async () => {
    resetMobileState('R0')
    mockFetch({ ...studentHomeHandlers, 'POST /api/auth/refresh': () => ok(session(user(), { refresh: 'R1' })) })

    const app = await renderApp()

    expect(await screen.findByText('Hoş geldiniz, Mehmet')).toBeTruthy()
    expect(app.getPathname()).toBe('/ogrenci')
    expect(storedRefreshToken()).toBe('R1')
  })

  it('goes to login and deletes the token when the server rejects it', async () => {
    resetMobileState('R-iptal')
    mockFetch({ 'POST /api/auth/refresh': () => ({ status: 401 }) })

    const app = await renderApp()

    expect(await screen.findByText('Danışmanlık Sistemi')).toBeTruthy()
    expect(app.getPathname()).toBe('/giris')
    expect(storedRefreshToken()).toBeNull()
  })

  it('keeps the token and offers a retry when the server cannot be reached', async () => {
    resetMobileState('R-kalsin')
    let online = false
    const calls = mockFetch({
      ...studentHomeHandlers,
      'POST /api/auth/refresh': () => (online ? ok(session(user(), { refresh: 'R-yeni' })) : { network: true }),
    })

    const app = await renderApp()

    expect(await screen.findByText('Sunucuya bağlanılamadı')).toBeTruthy()
    expect(storedRefreshToken()).toBe('R-kalsin')

    online = true
    await fireEvent.press(screen.getByRole('button', { name: 'Tekrar dene' }))

    expect(await screen.findByText('Hoş geldiniz, Mehmet')).toBeTruthy()
    expect(app.getPathname()).toBe('/ogrenci')
    expect(calls.filter((c) => c.key === 'POST /api/auth/refresh')).toHaveLength(2)
  })
})

describe('giriş ve rol yönlendirmesi', () => {
  async function loginAs(userInfo = user()) {
    resetMobileState()
    mockFetch({ ...studentHomeHandlers, ...advisorHomeHandlers, 'POST /api/auth/login': () => ok(session(userInfo)) })
    const app = await renderApp('/giris')
    await fireEvent.changeText(await screen.findByLabelText('Kurumsal e-posta'), userInfo.userName)
    await fireEvent.changeText(screen.getByLabelText('Şifre'), 'Demo123!')
    await fireEvent.press(screen.getByRole('button', { name: 'Giriş yap' }))
    return app
  }

  it('validates empty fields without calling the server', async () => {
    resetMobileState()
    const calls = mockFetch({})
    await renderApp('/giris')

    await fireEvent.press(await screen.findByRole('button', { name: 'Giriş yap' }))

    expect(screen.getByText('Kurumsal e-posta adresinizi yazın.')).toBeTruthy()
    expect(screen.getByText('Şifrenizi yazın.')).toBeTruthy()
    expect(calls).toHaveLength(0)
  })

  it('shows and hides the password with the reveal button', async () => {
    resetMobileState()
    mockFetch({})
    await renderApp('/giris')

    const password = await screen.findByLabelText('Şifre')
    expect(password.props.secureTextEntry).toBe(true)

    await fireEvent.press(screen.getByRole('button', { name: 'Şifreyi göster' }))
    expect(screen.getByLabelText('Şifre').props.secureTextEntry).toBe(false)
    expect(screen.getByRole('button', { name: 'Şifreyi göster' }).props.accessibilityState).toMatchObject({ selected: true })

    await fireEvent.press(screen.getByRole('button', { name: 'Şifreyi göster' }))
    expect(screen.getByLabelText('Şifre').props.secureTextEntry).toBe(true)
  })

  it('logs in with one click from the demo quick login buttons', async () => {
    resetMobileState()
    let loginBody: unknown
    mockFetch({
      ...studentHomeHandlers,
      'POST /api/auth/login': ({ body }) => {
        loginBody = body
        return ok(session(user()))
      },
    })
    const app = await renderApp('/giris')

    await fireEvent.press(await screen.findByRole('button', { name: 'Öğrenci olarak giriş yap (Elif Yıldırım)' }))

    expect(await screen.findByText('Hoş geldiniz, Mehmet')).toBeTruthy()
    expect(app.getPathname()).toBe('/ogrenci')
    expect(loginBody).toEqual({ email: '233301905@ogr.selcuk.edu.tr', password: 'Ogrenci2026!', rememberMe: false })
  })

  it('shows the server message when the login fails', async () => {
    resetMobileState()
    mockFetch({ 'POST /api/auth/login': () => ({ status: 401, body: { title: 'E-posta veya şifre hatalı.' } }) })
    await renderApp('/giris')

    await fireEvent.changeText(await screen.findByLabelText('Kurumsal e-posta'), 'x@selcuk.edu.tr')
    await fireEvent.changeText(screen.getByLabelText('Şifre'), 'y')
    await fireEvent.press(screen.getByRole('button', { name: 'Giriş yap' }))

    expect(await screen.findByText('E-posta veya şifre hatalı.')).toBeTruthy()
  })

  it('sends a student to the student tabs', async () => {
    const app = await loginAs()

    expect(await screen.findByText('Hoş geldiniz, Mehmet')).toBeTruthy()
    expect(app.getPathname()).toBe('/ogrenci')
    // Öğrenci sekme çubuğu ("Randevularım" ana sayfada kart başlığı olarak da geçer)
    expect(screen.getByText('Bildirimler')).toBeTruthy()
    expect(screen.queryByText('Öğrencilerim')).toBeNull()
  })

  it('sends an advisor to the advisor tabs', async () => {
    const app = await loginAs(advisor)

    expect(await screen.findByText('Hoş geldiniz, Ayşe Hoca')).toBeTruthy()
    expect(app.getPathname()).toBe('/danisman')
    expect(screen.getByText('Öğrencilerim')).toBeTruthy()
  })

  it('tells department admins that management screens are on the web', async () => {
    const app = await loginAs(deptAdmin)

    expect(await screen.findByText("Yönetim ekranları web'de")).toBeTruthy()
    expect(app.getPathname()).toBe('/web-gerekli')
  })

  it('does not let a student open the advisor area', async () => {
    resetMobileState('R0')
    mockFetch({ ...studentHomeHandlers, 'POST /api/auth/refresh': () => ok(session(user())) })

    const app = await renderApp('/danisman')

    expect(await screen.findByText('Hoş geldiniz, Mehmet')).toBeTruthy()
    expect(app.getPathname()).toBe('/ogrenci')
  })

  it('logs out from the tab header', async () => {
    resetMobileState('R0')
    const calls = mockFetch({
      'POST /api/auth/refresh': () => ok(session(user(), { refresh: 'R1' })),
      'POST /api/auth/logout': () => ({ status: 204 }),
    })
    const app = await renderApp()

    await fireEvent.press(await screen.findByRole('button', { name: 'Çıkış yap' }))

    expect(await screen.findByText('Danışmanlık Sistemi')).toBeTruthy()
    expect(app.getPathname()).toBe('/giris')
    expect(calls.find((c) => c.key === 'POST /api/auth/logout')!.body).toEqual({ refreshToken: 'R1' })
    expect(storedRefreshToken()).toBeNull()
  })
})

describe('rota klasörü', () => {
  it('contains only screens: test files under src/app would be bundled as routes', () => {
    // eslint-disable-next-line @typescript-eslint/no-require-imports
    const fs = require('fs') as typeof import('fs')
    const files = fs.readdirSync('src/app', { recursive: true }).map(String)
    expect(files.filter((f) => /\.test\.|__tests__/.test(f))).toEqual([])
  })
})

describe('hesap kurulumu: KVKK onayı (şifre adımı yok)', () => {
  it('asks for consent after the first login and then opens the home screen', async () => {
    let consentBody: unknown
    resetMobileState('R0')
    mockFetch({
      'POST /api/auth/refresh': () => ok(session(user({ kvkkConsentRequired: true }))),
      'GET /api/kvkk/documents': () => ok(kvkkDocuments),
      'POST /api/kvkk/consent': ({ body }) => {
        consentBody = body
        return ok(session(user(), { refresh: 'R-kvkk' }))
      },
      ...studentHomeHandlers,
    })
    const app = await renderApp()

    expect(await screen.findByText('Kişisel verilerin korunması')).toBeTruthy()
    expect(app.getPathname()).toBe('/kvkk')
    expect(screen.getByText('Hesap kurulumu')).toBeTruthy()
    expect(await screen.findByText('Verileriniz yalnızca danışmanlık için işlenir.')).toBeTruthy()
    const button = screen.getByRole('button', { name: 'Onaylıyorum, devam et' })
    await fireEvent.press(screen.getByRole('checkbox', { name: 'Aydınlatma metnini okudum.' }))
    // Bir madde eksikken devam edilemez
    expect(button.props.accessibilityState?.disabled).toBe(true)
    await fireEvent.press(screen.getByRole('checkbox', { name: 'Danışmanım görebilir.' }))
    await fireEvent.press(button)

    expect(await screen.findByText('Hoş geldiniz, Mehmet')).toBeTruthy()
    expect(app.getPathname()).toBe('/ogrenci')
    expect(storedRefreshToken()).toBe('R-kvkk')
    expect(consentBody).toEqual({ acceptedItems: ['notice', 'advisor-access'] })
  })

  it('opens KVKK directly when only consent is missing and blocks the tabs until then', async () => {
    resetMobileState('R0')
    mockFetch({
      'POST /api/auth/refresh': () => ok(session(user({ kvkkConsentRequired: true }))),
      'GET /api/kvkk/documents': () => ok(kvkkDocuments),
    })

    const app = await renderApp('/ogrenci')

    expect(await screen.findByText('Kişisel verilerin korunması')).toBeTruthy()
    expect(app.getPathname()).toBe('/kvkk')
  })

  it('has no password change screen (the password belongs to OBİS)', async () => {
    resetMobileState('R0')
    mockFetch({ 'POST /api/auth/refresh': () => ok(session(user())), ...studentHomeHandlers })

    await renderApp('/sifre-degistir')

    // Böyle bir ekran yok: şifre formu hiç çizilmez
    await waitFor(() => expect(screen.queryByLabelText('Geçici şifre')).toBeNull())
    expect(screen.queryByText('Yeni şifrenizi belirleyin')).toBeNull()
  })
})
