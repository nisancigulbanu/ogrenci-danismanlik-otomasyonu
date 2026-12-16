import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { emptyDashboardHandler, emptyStudentDashboardHandler, mockFetch, renderApp, session, user } from './test/utils'

const anonymous = { 'POST /api/auth/refresh': () => ({ status: 401 }) }
const kvkkNotice = { 'GET /api/kvkk/notice': () => ({ status: 200, body: { version: '1.0', content: '# Aydınlatma Metni' } }) }

describe('giriş ve yönlendirme', () => {
  it('redirects anonymous users to the login page', async () => {
    mockFetch(anonymous)

    renderApp('/ogrencilerim')

    expect(await screen.findByRole('heading', { name: 'Giriş yap' })).toBeInTheDocument()
  })

  it('shows field errors without calling the server', async () => {
    const calls = mockFetch(anonymous)
    renderApp('/giris')

    await userEvent.click(await screen.findByRole('button', { name: 'Giriş yap' }))

    expect(screen.getByText('Kurumsal e-posta adresinizi girin.')).toBeInTheDocument()
    expect(calls.some((c) => c.key === 'POST /api/auth/login')).toBe(false)
  })

  it('shows the server message for wrong credentials', async () => {
    mockFetch({
      ...anonymous,
      'POST /api/auth/login': () => ({ status: 401, body: { title: 'E-posta veya şifre hatalı.' } }),
    })
    renderApp('/giris')

    await userEvent.type(await screen.findByLabelText('Kurumsal e-posta'), 'ayse.kaya@selcuk.edu.tr')
    await userEvent.type(screen.getByLabelText('Şifre'), 'yanlis')
    await userEvent.click(screen.getByRole('button', { name: 'Giriş yap' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('E-posta veya şifre hatalı.')
  })

  it('sends remember me choice and goes to KVKK consent when required', async () => {
    let loginBody: unknown
    mockFetch({
      ...anonymous,
      ...kvkkNotice,
      'POST /api/auth/login': ({ body }) => {
        loginBody = body
        return { status: 200, body: session(user({ kvkkConsentRequired: true })) }
      },
    })
    renderApp('/giris')

    await userEvent.type(await screen.findByLabelText('Kurumsal e-posta'), 'ayse.kaya@selcuk.edu.tr')
    await userEvent.type(screen.getByLabelText('Şifre'), 'Demo123!')
    await userEvent.click(screen.getByLabelText('Beni hatırla'))
    await userEvent.click(screen.getByRole('button', { name: 'Giriş yap' }))

    expect(await screen.findByRole('heading', { name: 'Kişisel verilerin korunması' })).toBeInTheDocument()
    expect(loginBody).toEqual({ email: 'ayse.kaya@selcuk.edu.tr', password: 'Demo123!', rememberMe: true })
  })

  it('logs in with one click from the demo quick login buttons', async () => {
    let loginBody: unknown
    mockFetch({
      ...anonymous,
      ...kvkkNotice,
      'POST /api/auth/login': ({ body }) => {
        loginBody = body
        return { status: 200, body: session(user({ kvkkConsentRequired: true })) }
      },
    })
    renderApp('/giris')

    await userEvent.click(await screen.findByRole('button', { name: 'Danışman olarak giriş yap (Ayşe Kaya)' }))

    expect(await screen.findByRole('heading', { name: 'Kişisel verilerin korunması' })).toBeInTheDocument()
    expect(loginBody).toEqual({ email: 'akaya@selcuk.edu.tr', password: 'Danisman2026!', rememberMe: false })
  })

  it('switches the OBİS source and fills quick login from the selected source', async () => {
    const options = [
      { key: 'Mock', label: 'Sahte OBİS', baseUrl: 'http://localhost:5250/testapi' },
      { key: 'School', label: 'Okul test API', baseUrl: 'https://tf.selcuk.edu.tr/testapi' },
    ]
    let selected: unknown
    let loginBody: unknown
    mockFetch({
      ...anonymous,
      ...kvkkNotice,
      'GET /api/dev/obis-source': () => ({ status: 200, body: { current: 'Mock', options, ready: true, students: 54, message: null } }),
      'PUT /api/dev/obis-source': ({ body }) => {
        selected = body
        return { status: 200, body: { current: 'School', options, ready: true, students: 16, message: null } }
      },
      'POST /api/auth/login': ({ body }) => {
        loginBody = body
        return { status: 200, body: session(user({ kvkkConsentRequired: true })) }
      },
    })
    renderApp('/giris')

    const mock = await screen.findByRole('radio', { name: 'Sahte OBİS' })
    expect(mock).toHaveAttribute('aria-checked', 'true')
    expect(screen.getByText('54 aktif öğrenci yüklü.')).toBeInTheDocument()

    await userEvent.click(screen.getByRole('radio', { name: 'Okul test API' }))

    expect(await screen.findByText('16 aktif öğrenci yüklü.')).toBeInTheDocument()
    expect(selected).toEqual({ source: 'School' })
    expect(screen.getByRole('radio', { name: 'Okul test API' })).toHaveAttribute('aria-checked', 'true')
    expect(screen.queryByRole('button', { name: 'Danışman olarak giriş yap (Ayşe Kaya)' })).not.toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Danışman olarak giriş yap (Ecrin Karaca)' }))

    expect(await screen.findByRole('heading', { name: 'Kişisel verilerin korunması' })).toBeInTheDocument()
    expect(loginBody).toEqual({ email: 'ekaraca@selcuk.edu.tr', password: 'Danisman2026!', rememberMe: false })
  })

  it('completes the address with the domain of the chosen account tab (Salı revizyonu, madde 6)', async () => {
    localStorage.removeItem('giris-hesap-turu')   // önceki testlerde seçilen sekme hatırlanmasın
    const bodies: unknown[] = []
    mockFetch({
      ...anonymous,
      'POST /api/auth/login': ({ body }) => {
        bodies.push(body)
        return { status: 401, body: { title: 'E-posta veya şifre hatalı.' } }
      },
    })
    renderApp('/giris')

    // Öğrenci sekmesi: yalnızca numara yazılır, uzantı sabit
    const email = await screen.findByLabelText('Kurumsal e-posta')
    expect(screen.getByRole('tab', { name: 'Öğrenci' })).toHaveAttribute('aria-selected', 'true')
    expect(screen.getByText('@ogr.selcuk.edu.tr')).toBeInTheDocument()
    await userEvent.type(email, '220201034')
    await userEvent.type(screen.getByLabelText('Şifre'), 'Demo123!')
    await userEvent.click(screen.getByRole('button', { name: 'Giriş yap' }))
    await screen.findByRole('alert')

    // Akademisyen sekmesi: uzantı değişir
    await userEvent.click(screen.getByRole('tab', { name: 'Akademisyen' }))
    expect(screen.getByText('@selcuk.edu.tr')).toBeInTheDocument()
    await userEvent.clear(email)
    await userEvent.type(email, 'akaya')
    await userEvent.click(screen.getByRole('button', { name: 'Giriş yap' }))

    await waitFor(() => expect(bodies).toHaveLength(2))
    expect(bodies.map((b) => (b as { email: string }).email)).toEqual(['220201034@ogr.selcuk.edu.tr', 'akaya@selcuk.edu.tr'])
  })

  it('switches the tab when a full address is typed', async () => {
    mockFetch(anonymous)
    renderApp('/giris')

    await userEvent.type(await screen.findByLabelText('Kurumsal e-posta'), 'akaya@selcuk.edu.tr')

    expect(screen.getByRole('tab', { name: 'Akademisyen' })).toHaveAttribute('aria-selected', 'true')
    expect(screen.queryByText('@selcuk.edu.tr')).not.toBeInTheDocument()   // tam adres yazıldı, ek gizli
  })

  it('switches to dark mode and remembers the choice', async () => {
    mockFetch(anonymous)
    document.documentElement.dataset.theme = 'light'
    localStorage.removeItem('odbs-theme')
    renderApp('/giris')

    const toggle = await screen.findByRole('button', { name: 'Karanlık mod' })
    expect(toggle).toHaveAttribute('aria-pressed', 'false')
    await userEvent.click(toggle)

    expect(document.documentElement.dataset.theme).toBe('dark')
    expect(localStorage.getItem('odbs-theme')).toBe('dark')
    expect(toggle).toHaveAttribute('aria-pressed', 'true')

    await userEvent.click(toggle)
    expect(document.documentElement.dataset.theme).toBe('light')
    expect(localStorage.getItem('odbs-theme')).toBe('light')
  })

  it('shows the university logo next to the system name', async () => {
    mockFetch(anonymous)
    renderApp('/giris')

    await screen.findByRole('heading', { name: 'Giriş yap' })
    expect(document.querySelector('img[src="/selcuk-logo.png"]')).not.toBeNull()
  })

  it('shows and hides the password with the reveal button', async () => {
    mockFetch(anonymous)
    renderApp('/giris')

    const password = await screen.findByLabelText('Şifre')
    await userEvent.type(password, 'Demo123!')
    expect(password).toHaveAttribute('type', 'password')

    const reveal = screen.getByRole('button', { name: 'Şifreyi göster' })
    expect(reveal).toHaveAttribute('aria-pressed', 'false')
    await userEvent.click(reveal)
    expect(password).toHaveAttribute('type', 'text')
    expect(password).toHaveValue('Demo123!')
    expect(reveal).toHaveAttribute('aria-pressed', 'true')

    await userEvent.click(reveal)
    expect(password).toHaveAttribute('type', 'password')
  })

  it('explains that the password belongs to OBİS and has no password change page', async () => {
    mockFetch(anonymous)
    renderApp('/giris')

    await userEvent.click(await screen.findByRole('button', { name: 'Şifremi unuttum' }))

    expect(screen.getByText(/şifrenizi saklamaz/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Okul hesabıyla giriş/ })).not.toBeInTheDocument()
  })

  it('goes straight to KVKK step when consent is required (no password step)', async () => {
    mockFetch({
      'POST /api/auth/refresh': () => ({ status: 200, body: session(user({ kvkkConsentRequired: true })) }),
      ...kvkkNotice,
    })

    renderApp('/sifre-degistir')

    expect(await screen.findByRole('heading', { name: 'Kişisel verilerin korunması' })).toBeInTheDocument()
    expect(screen.getByText('Hesap kurulumu')).toBeInTheDocument()
  })

  it('restores session on page load from refresh cookie', async () => {
    mockFetch({ 'POST /api/auth/refresh': () => ({ status: 200, body: session() }) })

    renderApp('/ogrencilerim')

    expect(await screen.findByRole('heading', { name: 'Öğrencilerim' })).toBeInTheDocument()
  })
})

describe('menü', () => {
  it('shows advisor menu items and advisor panel as home', async () => {
    mockFetch({ 'POST /api/auth/refresh': () => ({ status: 200, body: session() }), ...emptyDashboardHandler })

    renderApp('/')

    expect(await screen.findByRole('heading', { name: 'Hoş geldiniz, Ayşe Hoca' })).toBeInTheDocument()
    const nav = screen.getByRole('navigation')
    expect(nav).toHaveTextContent('Öğrencilerim')
    expect(nav).toHaveTextContent('Randevular')
    expect(nav).not.toHaveTextContent('Belgelerim')
    expect(nav).not.toHaveTextContent('Mesajlar')
  })

  it('shows student menu items and student home', async () => {
    mockFetch({
      'POST /api/auth/refresh': () => ({
        status: 200,
        body: session(user({ roles: ['Student'], displayName: 'Mehmet Yılmaz', studentId: 5, advisorId: null })),
      }),
      ...emptyStudentDashboardHandler,
    })

    renderApp('/')

    expect(await screen.findByRole('heading', { name: 'Hoş geldiniz, Mehmet' })).toBeInTheDocument()
    const nav = screen.getByRole('navigation')
    expect(nav).toHaveTextContent('Belgelerim')
    expect(nav).not.toHaveTextContent('Öğrencilerim')
    expect(screen.queryByRole('button', { name: /görünümüne geç/ })).not.toBeInTheDocument()
  })

  it('lets the department head switch between advisor and department head views', async () => {
    const head = user({ displayName: 'Prof. Dr. Furkan Sarı', availableRoles: ['Advisor', 'DepartmentAdmin'] })
    let switchBody: unknown
    mockFetch({
      'POST /api/auth/refresh': () => ({ status: 200, body: session(head) }),
      'POST /api/auth/switch-role': ({ body }) => {
        switchBody = body
        return {
          status: 200,
          body: session({ ...head, roles: ['DepartmentAdmin'], advisorId: null, departmentId: 1 }, 'access-2'),
        }
      },
      'GET /api/students': () => ({ status: 200, body: { items: [], totalCount: 0, page: 1, pageSize: 20 } }),
      ...emptyDashboardHandler,
    })

    renderApp('/')

    await userEvent.click(await screen.findByRole('button', { name: 'Bölüm başkanı görünümüne geç' }))

    expect(switchBody).toEqual({ role: 'DepartmentAdmin' })
    expect(await screen.findByRole('button', { name: 'Danışman görünümüne geç' })).toBeInTheDocument()
    const nav = screen.getByRole('navigation')
    expect(nav).toHaveTextContent('Danışman atamaları')
    expect(nav).not.toHaveTextContent('Öğrencilerim')
  })
})
