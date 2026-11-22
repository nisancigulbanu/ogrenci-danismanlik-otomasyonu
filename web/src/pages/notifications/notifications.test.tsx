import { fireEvent, screen, within } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import type { NotificationItem, NotificationList } from '../../api/types'
import { badgeCount, formatNotificationTime } from '../../lib/notifications'
import { emptyDashboardHandler, mockFetch, renderApp, session, user } from '../../test/utils'

const advisorSession = { 'POST /api/auth/refresh': () => ({ status: 200, body: session() }) }
const studentSession = {
  'POST /api/auth/refresh': () => ({
    status: 200,
    body: session(user({ userName: '220201034', displayName: 'Mehmet Yılmaz', roles: ['Student'], studentId: 1, advisorId: null })),
  }),
}

function item(overrides: Partial<NotificationItem>): NotificationItem {
  return {
    id: 1,
    type: 'AppointmentRequested',
    title: 'Yeni randevu talebi',
    body: 'Mehmet Yılmaz · 28 Eki 2026, 14:00 · Ders seçimi',
    link: '/bildirimler',
    createdAt: new Date().toISOString(),
    updatedAt: new Date().toISOString(),
    isRead: false,
    ...overrides,
  }
}

function list(items: NotificationItem[], unreadCount = items.filter((i) => !i.isRead).length): { status: number; body: NotificationList } {
  return { status: 200, body: { items, totalCount: items.length, page: 1, pageSize: 10, unreadCount } }
}

const summary = (unreadCount: number, pendingAppointmentCount = 0, pendingDocumentCount = 0) => ({
  status: 200,
  body: { unreadCount, pendingAppointmentCount, pendingDocumentCount },
})

describe('zil menüsü', () => {
  it('shows the unread count and opens the latest notifications', async () => {
    mockFetch({
      ...advisorSession,
      ...emptyDashboardHandler,
      'GET /api/notifications/summary': () => summary(2),
      'GET /api/notifications': () =>
        list([item({ id: 1 }), item({ id: 2, title: 'Yeni belge', body: 'Mehmet Yılmaz · Staj belgesi', isRead: true })], 2),
    })

    renderApp('/panel')

    const bell = await screen.findByRole('button', { name: 'Bildirimler, 2 okunmamış' })
    expect(bell).toHaveAttribute('aria-expanded', 'false')
    expect(bell).toHaveTextContent('2')

    fireEvent.click(bell)
    const panel = await screen.findByRole('region', { name: 'Bildirimler' })
    const items = await within(panel).findAllByRole('listitem')
    expect(items[0]).toHaveTextContent('Yeni randevu talebi')
    expect(items[0]).toHaveTextContent('Yeni')
    expect(items[0]).toHaveTextContent('az önce')
    expect(items[1]).toHaveTextContent('Yeni belge')
    expect(within(items[1]!).queryByText('Yeni')).not.toBeInTheDocument()
    expect(within(panel).getByRole('link', { name: 'Tümünü gör' })).toHaveAttribute('href', '/bildirimler')
  })

  it('marks a clicked notification as read and follows its link', async () => {
    const calls = mockFetch({
      ...advisorSession,
      ...emptyDashboardHandler,
      'GET /api/notifications/summary': () => summary(1),
      'GET /api/notifications': () => list([item({ id: 7, link: '/bildirimler' })]),
      'POST /api/notifications/7/read': () => ({ status: 204 }),
    })

    renderApp('/panel')

    fireEvent.click(await screen.findByRole('button', { name: /Bildirimler, 1 okunmamış/ }))
    fireEvent.click(await screen.findByRole('button', { name: /Yeni randevu talebi/ }))

    expect(await screen.findByRole('heading', { name: 'Bildirimler' })).toBeInTheDocument()
    await vi.waitFor(() => expect(calls.some((c) => c.key === 'POST /api/notifications/7/read')).toBe(true))
    expect(screen.queryByRole('region', { name: 'Bildirimler' })).not.toBeInTheDocument()
  })

  it('marks all as read and closes with Escape returning focus', async () => {
    const calls = mockFetch({
      ...advisorSession,
      ...emptyDashboardHandler,
      'GET /api/notifications/summary': () => summary(12),
      'GET /api/notifications': () => list([item({ id: 1 })], 12),
      'POST /api/notifications/read-all': () => ({ status: 204 }),
    })

    renderApp('/panel')

    const bell = await screen.findByRole('button', { name: 'Bildirimler, 12 okunmamış' })
    expect(bell).toHaveTextContent('9+')
    fireEvent.click(bell)
    fireEvent.click(await screen.findByRole('button', { name: 'Tümünü okundu işaretle' }))
    await vi.waitFor(() => expect(calls.some((c) => c.key === 'POST /api/notifications/read-all')).toBe(true))
    // İşlemden sonra okunmamış sayısı yeniden sorulur
    await vi.waitFor(() => expect(calls.filter((c) => c.key === 'GET /api/notifications/summary').length).toBeGreaterThan(1))

    fireEvent.keyDown(document, { key: 'Escape' })
    expect(screen.queryByRole('region', { name: 'Bildirimler' })).not.toBeInTheDocument()
    expect(bell).toHaveFocus()
  })

  it('refreshes the bell count when the notifications page loads new items', async () => {
    // Liste yeni bildirimi getirirken rozet 60 sn'lik döngüyü beklememeli
    let summaryCalls = 0
    mockFetch({
      ...advisorSession,
      'GET /api/notifications/summary': () => summary(++summaryCalls === 1 ? 1 : 2),
      'GET /api/notifications': () => list([item({ id: 1 }), item({ id: 2 })], 2),
    })

    renderApp('/bildirimler')

    expect(await screen.findByRole('heading', { name: 'Bildirimler' })).toBeInTheDocument()
    expect(await screen.findByRole('button', { name: 'Bildirimler, 2 okunmamış' })).toBeInTheDocument()
  })

  it('refreshes the bell count when the bell menu loads its list', async () => {
    let summaryCalls = 0
    mockFetch({
      ...advisorSession,
      ...emptyDashboardHandler,
      'GET /api/notifications/summary': () => summary(++summaryCalls === 1 ? 1 : 3),
      'GET /api/notifications': () => list([item({ id: 1 })], 3),
    })

    renderApp('/panel')

    fireEvent.click(await screen.findByRole('button', { name: 'Bildirimler, 1 okunmamış' }))
    expect(await screen.findByRole('button', { name: 'Bildirimler, 3 okunmamış' })).toBeInTheDocument()
  })

  it('shows an empty state', async () => {
    mockFetch({ ...advisorSession, ...emptyDashboardHandler, 'GET /api/notifications': () => list([]) })

    renderApp('/panel')

    fireEvent.click(await screen.findByRole('button', { name: 'Bildirimler' }))
    expect(await screen.findByText('Bildiriminiz yok.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Tümünü okundu işaretle' })).not.toBeInTheDocument()
  })
})

describe('menü rozetleri', () => {
  it('shows pending counts next to advisor menu items', async () => {
    mockFetch({ ...advisorSession, ...emptyDashboardHandler, 'GET /api/notifications/summary': () => summary(0, 3, 1) })

    renderApp('/panel')

    const nav = await screen.findByRole('navigation')
    expect(await within(nav).findByRole('link', { name: /^Randevular\s*3\s*bekleyen$/ })).toHaveAttribute('href', '/randevular')
    expect(within(nav).getByRole('link', { name: /^Belgeler\s*1\s*bekleyen$/ })).toHaveAttribute('href', '/belgeler')
    expect(within(nav).getByRole('link', { name: 'Öğrencilerim' })).toBeInTheDocument()
  })
})

describe('bildirimler sayfası', () => {
  it('lists notifications and filters unread ones', async () => {
    const calls = mockFetch({
      ...studentSession,
      'GET /api/notifications/summary': () => summary(1),
      'GET /api/notifications': ({ query }) =>
        query.get('unreadOnly') === 'true'
          ? list([item({ id: 2, title: 'Randevunuz onaylandı', link: '/randevularim' })], 1)
          : list(
              [
                item({ id: 2, title: 'Randevunuz onaylandı', link: '/randevularim' }),
                item({ id: 1, title: 'Belgeniz incelendi', isRead: true, updatedAt: '2026-10-14T09:00:00Z' }),
              ],
              1,
            ),
    })

    renderApp('/bildirimler')

    expect(await screen.findByText('Belgeniz incelendi')).toBeInTheDocument()
    expect(screen.getByText('14 Eki 2026')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Tümü' })).toHaveAttribute('aria-pressed', 'true')

    fireEvent.click(screen.getByRole('button', { name: 'Okunmamış (1)' }))
    expect(await screen.findByText('Randevunuz onaylandı')).toBeInTheDocument()
    expect(screen.queryByText('Belgeniz incelendi')).not.toBeInTheDocument()
    expect(calls.some((c) => c.key === 'GET /api/notifications' && c.query.get('unreadOnly') === 'true')).toBe(true)
  })

  it('shows empty state for admins', async () => {
    mockFetch({
      'POST /api/auth/refresh': () => ({
        status: 200,
        body: session(user({ userName: 'bolum.admin', roles: ['DepartmentAdmin'], advisorId: null, departmentId: 1 })),
      }),
      'GET /api/notifications': () => list([]),
    })

    renderApp('/bildirimler')

    expect(await screen.findByText('Bildiriminiz yok.')).toBeInTheDocument()
  })
})

describe('bildirim metinleri', () => {
  it('formats relative times and badge counts', () => {
    const now = new Date(2026, 10, 21, 15, 0)
    expect(formatNotificationTime(new Date(2026, 10, 21, 14, 59, 40).toISOString(), now)).toBe('az önce')
    expect(formatNotificationTime(new Date(2026, 10, 21, 14, 45).toISOString(), now)).toBe('15 dk önce')
    expect(formatNotificationTime(new Date(2026, 10, 21, 9, 0).toISOString(), now)).toBe('6 saat önce')
    expect(formatNotificationTime(new Date(2026, 10, 20, 22, 0).toISOString(), now)).toBe('dün')
    expect(formatNotificationTime(new Date(2026, 10, 14, 9, 0).toISOString(), now)).toBe('14 Kas 2026')
    expect(badgeCount(9)).toBe('9')
    expect(badgeCount(10)).toBe('9+')
  })
})
