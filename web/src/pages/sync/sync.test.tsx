import { fireEvent, screen, within } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import type { SyncRunItem, SyncStatus } from '../../api/types'
import { syncDuration } from '../../lib/sync'
import { mockFetch, renderApp, session, user } from '../../test/utils'

const sysAdmin = user({ id: 'u9', userName: 'sistem.admin', displayName: 'Sistem Yöneticisi', roles: ['SystemAdmin'], advisorId: null })
const sysAdminSession = { 'POST /api/auth/refresh': () => ({ status: 200, body: session(sysAdmin) }) }

function status(overrides: Partial<SyncStatus> = {}): SyncStatus {
  return {
    isRunning: false,
    lastSucceededAt: '2026-11-21T23:00:30Z',
    lastFinishedAt: '2026-11-21T23:00:30Z',
    lastSucceeded: true,
    scheduleEnabled: true,
    nextScheduledAt: '2026-11-22T23:00:00Z',
    source: 'Fake',
    ...overrides,
  }
}

function run(overrides: Partial<SyncRunItem>): SyncRunItem {
  return {
    id: 1,
    startedAt: '2026-11-21T23:00:00Z',
    finishedAt: '2026-11-21T23:00:30Z',
    trigger: 'Scheduled',
    succeeded: true,
    inserted: 3,
    updated: 12,
    deactivated: 1,
    errorMessage: null,
    ...overrides,
  }
}

const page = (items: SyncRunItem[], totalCount = items.length) => ({ status: 200, body: { items, totalCount, page: 1, pageSize: 20 } })

describe('OBİS senkronizasyonu ekranı', () => {
  it('is the landing page of the system admin and shows status and history', async () => {
    mockFetch({
      ...sysAdminSession,
      'GET /api/admin/sync': () => ({ status: 200, body: status() }),
      'GET /api/admin/sync/runs': () =>
        page([
          run({ id: 2, startedAt: '2026-11-22T09:00:00Z', finishedAt: '2026-11-22T09:00:01Z', trigger: 'Manual', succeeded: false,
            errorMessage: 'OBİS verisi doğrulanamadı: Ders kaydı: 1 kayıtta ders bilinmiyor.' }),
          run({ id: 1 }),
        ]),
    })

    renderApp('/')

    expect(await screen.findByRole('heading', { name: 'OBİS senkronizasyonu' })).toBeInTheDocument()
    expect(await screen.findByText('Sahte veri')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'OBİS senkronizasyonu' })).toHaveAttribute('href', '/senkronizasyon')

    const rows = within(await screen.findByRole('table')).getAllByRole('row')
    expect(rows[1]).toHaveTextContent('Elle')
    expect(rows[1]).toHaveTextContent('Başarısız')
    expect(rows[1]).toHaveTextContent('Ders kaydı: 1 kayıtta ders bilinmiyor')
    expect(rows[1]).toHaveTextContent('—')
    expect(rows[2]).toHaveTextContent('Gece görevi')
    expect(rows[2]).toHaveTextContent('Başarılı')
    expect(rows[2]).toHaveTextContent('3121')
    expect(rows[2]).toHaveTextContent('30 sn')
    expect(screen.getByText('2 çalışmadan 1–2 gösteriliyor')).toBeInTheDocument()
  })

  it('says when the nightly job is off and warns after a failed run', async () => {
    mockFetch({
      ...sysAdminSession,
      'GET /api/admin/sync': () => ({ status: 200, body: status({ scheduleEnabled: false, nextScheduledAt: null, lastSucceeded: false }) }),
      'GET /api/admin/sync/runs': () => page([]),
    })

    renderApp('/senkronizasyon')

    expect(await screen.findByText('Gece görevi kapalı')).toBeInTheDocument()
    expect(screen.getByText('Son çalışma başarısız oldu; mevcut veri korundu. Ayrıntı aşağıdaki geçmişte.')).toBeInTheDocument()
    expect(screen.getByText('Henüz çalışma yok.')).toBeInTheDocument()
  })

  it('starts a run, disables the button while running and refreshes history when done', async () => {
    let running = false
    let statusCalls = 0
    const calls = mockFetch({
      ...sysAdminSession,
      'GET /api/admin/sync': () => {
        statusCalls++
        // Başlatıldıktan sonraki ilk sorguda hâlâ çalışıyor, sonra bitmiş
        if (running && statusCalls > 2) running = false
        return { status: 200, body: status({ isRunning: running }) }
      },
      'GET /api/admin/sync/runs': () => page([run({ id: 1 })]),
      'POST /api/admin/sync/run': () => {
        running = true
        return { status: 202, body: status({ isRunning: true }) }
      },
    })
    vi.useFakeTimers({ shouldAdvanceTime: true })
    try {
      renderApp('/senkronizasyon')

      // Düğme durum yüklenene kadar pasiftir
      await screen.findByText('Sahte veri')
      fireEvent.click(screen.getByRole('button', { name: 'Şimdi çalıştır' }))

      expect(await screen.findByRole('button', { name: 'Çalışıyor…' })).toBeDisabled()
      expect(screen.getByText('Senkronizasyon çalışıyor. Bitince geçmiş kendiliğinden yenilenir.')).toBeInTheDocument()
      const runsBefore = calls.filter((c) => c.key === 'GET /api/admin/sync/runs').length

      await vi.advanceTimersByTimeAsync(3000)
      await vi.advanceTimersByTimeAsync(3000)

      expect(await screen.findByRole('button', { name: 'Şimdi çalıştır' })).toBeEnabled()
      await vi.waitFor(() => expect(calls.filter((c) => c.key === 'GET /api/admin/sync/runs').length).toBeGreaterThan(runsBefore))
    } finally {
      vi.useRealTimers()
    }
  })

  it('shows the conflict message when a run is already in progress', async () => {
    mockFetch({
      ...sysAdminSession,
      'GET /api/admin/sync': () => ({ status: 200, body: status() }),
      'GET /api/admin/sync/runs': () => page([]),
      'POST /api/admin/sync/run': () => ({
        status: 409,
        body: { title: 'Senkronizasyon şu anda çalışıyor. Bitince yeniden deneyin.', status: 409, code: 'Conflict' },
      }),
    })

    renderApp('/senkronizasyon')
    await screen.findByText('Sahte veri')
    fireEvent.click(screen.getByRole('button', { name: 'Şimdi çalıştır' }))

    expect(await screen.findByText('Senkronizasyon şu anda çalışıyor. Bitince yeniden deneyin.')).toBeInTheDocument()
  })

  it('is not available to other roles', async () => {
    const calls = mockFetch({
      'POST /api/auth/refresh': () => ({ status: 200, body: session(user({ roles: ['DepartmentAdmin'], advisorId: null, departmentId: 1 })) }),
    })

    renderApp('/senkronizasyon')

    expect(await screen.findByRole('heading', { level: 1 })).not.toHaveTextContent('OBİS senkronizasyonu')
    expect(calls.some((c) => c.key.startsWith('GET /api/admin/sync'))).toBe(false)
  })

  it('formats durations', () => {
    expect(syncDuration({ startedAt: '2026-11-22T09:00:00Z', finishedAt: '2026-11-22T09:00:00.400Z' })).toBe("1 sn'den kısa")
    expect(syncDuration({ startedAt: '2026-11-22T09:00:00Z', finishedAt: '2026-11-22T09:02:05Z' })).toBe('2 dk 5 sn')
  })
})
