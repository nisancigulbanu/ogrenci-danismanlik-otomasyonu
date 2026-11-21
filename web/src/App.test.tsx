import { screen } from '@testing-library/react'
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

    expect(screen.getByText('Öğrenci no veya kullanıcı adınızı girin.')).toBeInTheDocument()
    expect(calls.some((c) => c.key === 'POST /api/auth/login')).toBe(false)
  })

  it('shows the server message for wrong credentials', async () => {
    mockFetch({
      ...anonymous,
      'POST /api/auth/login': () => ({ status: 401, body: { title: 'Kullanıcı adı veya şifre hatalı.' } }),
    })
    renderApp('/giris')

    await userEvent.type(await screen.findByLabelText('Öğrenci no veya kullanıcı adı'), 'ayse.kaya')
    await userEvent.type(screen.getByLabelText('Şifre'), 'yanlis')
    await userEvent.click(screen.getByRole('button', { name: 'Giriş yap' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Kullanıcı adı veya şifre hatalı.')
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

    await userEvent.type(await screen.findByLabelText('Öğrenci no veya kullanıcı adı'), 'ayse.kaya')
    await userEvent.type(screen.getByLabelText('Şifre'), 'Demo123!')
    await userEvent.click(screen.getByLabelText('Beni hatırla'))
    await userEvent.click(screen.getByRole('button', { name: 'Giriş yap' }))

    expect(await screen.findByRole('heading', { name: 'Kişisel verilerin korunması' })).toBeInTheDocument()
    expect(loginBody).toEqual({ userName: 'ayse.kaya', password: 'Demo123!', rememberMe: true })
  })

  it('asks for password change before KVKK when both are required', async () => {
    mockFetch({
      'POST /api/auth/refresh': () => ({
        status: 200,
        body: session(user({ mustChangePassword: true, kvkkConsentRequired: true })),
      }),
      ...kvkkNotice,
    })

    renderApp('/kvkk')

    expect(await screen.findByRole('heading', { name: 'Yeni şifrenizi belirleyin' })).toBeInTheDocument()
    expect(screen.getByText('Hesap kurulumu · Adım 1 / 2')).toBeInTheDocument()
  })

  it('moves to KVKK step after password is changed', async () => {
    mockFetch({
      'POST /api/auth/refresh': () => ({
        status: 200,
        body: session(user({ mustChangePassword: true, kvkkConsentRequired: true })),
      }),
      'POST /api/auth/change-password': () => ({ status: 200, body: session(user({ kvkkConsentRequired: true })) }),
      ...kvkkNotice,
    })
    renderApp('/sifre-degistir')

    await userEvent.type(await screen.findByLabelText('Geçici şifre'), 'Gecici12')
    await userEvent.type(screen.getByLabelText('Yeni şifre'), 'YeniSifre123')
    await userEvent.type(screen.getByLabelText('Yeni şifre (tekrar)'), 'YeniSifre123')
    await userEvent.click(screen.getByRole('button', { name: 'Şifremi değiştir' }))

    expect(await screen.findByRole('heading', { name: 'Kişisel verilerin korunması' })).toBeInTheDocument()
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
  })
})
