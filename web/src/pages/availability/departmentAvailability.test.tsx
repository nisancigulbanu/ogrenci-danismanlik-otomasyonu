import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { DepartmentAvailability } from '../../api/types'
import { formatMinutes, termOptionLabel } from '../../lib/availabilityTerms'
import { mockFetch, renderApp, session, user } from '../../test/utils'

const departmentSession = {
  'POST /api/auth/refresh': () => ({
    status: 200,
    body: session(user({ userName: 'bolum.admin', displayName: 'Bölüm Başkanı', roles: ['DepartmentAdmin'], advisorId: null, departmentId: 1 })),
  }),
}

function data(overrides: Partial<DepartmentAvailability> = {}): DepartmentAvailability {
  return {
    departmentName: 'Bilgisayar Mühendisliği',
    facultyName: 'Mühendislik Fakültesi',
    academicYear: '2026-2027',
    season: 'Fall',
    termLabel: '2026–2027 Güz',
    slotMinutes: 20,
    missingCount: 1,
    terms: [
      { academicYear: '2026-2027', season: 'Spring', label: '2026–2027 Bahar', isCurrent: false, isEditable: false, hasWindows: false },
      { academicYear: '2026-2027', season: 'Fall', label: '2026–2027 Güz', isCurrent: true, isEditable: false, hasWindows: true },
      { academicYear: '2025-2026', season: 'Spring', label: '2025–2026 Bahar', isCurrent: false, isEditable: false, hasWindows: true },
    ],
    advisors: [
      {
        advisorId: 1,
        title: 'Dr. Öğr. Üyesi',
        firstName: 'Ayşe',
        lastName: 'Kaya',
        email: 'ayse.kaya@ornek.edu.tr',
        fullName: 'Dr. Öğr. Üyesi Ayşe Kaya',
        weeklyMinutes: 140,
        windows: [
          { dayOfWeek: 'Monday', startTime: '10:00:00', endTime: '11:00:00' },
          { dayOfWeek: 'Monday', startTime: '14:00:00', endTime: '14:40:00' },
          { dayOfWeek: 'Friday', startTime: '09:00:00', endTime: '10:00:00' },
        ],
      },
      {
        advisorId: 2,
        title: 'Prof. Dr.',
        firstName: 'Veli',
        lastName: 'Demir',
        email: 'veli.demir@ornek.edu.tr',
        fullName: 'Prof. Dr. Veli Demir',
        weeklyMinutes: 0,
        windows: [],
      },
    ],
    ...overrides,
  }
}

const saved: string[] = []
beforeEach(() => {
  saved.length = 0
  vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: vi.fn(() => 'blob:sahte'), revokeObjectURL: vi.fn() }))
  vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
    saved.push(this.download)
  })
})

describe('görüşme saatleri yardımcıları (8.5)', () => {
  it('formats weekly minutes', () => {
    expect(formatMinutes(45)).toBe('45 dk')
    expect(formatMinutes(180)).toBe('3 sa')
    expect(formatMinutes(140)).toBe('2 sa 20 dk')
  })

  it('labels current and next terms; read-only note only for advisors', () => {
    const terms = data().terms
    expect(terms.map((t) => termOptionLabel(t, terms, false))).toEqual([
      '2026–2027 Bahar (sonraki dönem)',
      '2026–2027 Güz (bu dönem)',
      '2025–2026 Bahar',
    ])
  })
})

describe('bölüm başkanı: görüşme saatleri (8.5)', () => {
  it('shows each advisors weekly hours and who has not entered any', async () => {
    mockFetch({ ...departmentSession, 'GET /api/department/availability': () => ({ status: 200, body: data() }) })

    renderApp('/gorusme-saatleri')

    expect(await screen.findByRole('heading', { name: 'Görüşme saatleri' })).toBeInTheDocument()
    expect(await screen.findByText('Bilgisayar Mühendisliği · 2026–2027 Güz · 2 danışman')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Görüşme saatleri' })).toBeInTheDocument()
    expect(screen.getByRole('alert')).toHaveTextContent('1 danışman 2026–2027 Güz dönemi için görüşme saati girmemiş')

    const table = screen.getByRole('table', { name: '2026–2027 Güz danışman görüşme saatleri' })
    expect(within(table).getAllByRole('columnheader').map((h) => h.textContent)).toEqual([
      'Danışman', 'Pazartesi', 'Salı', 'Çarşamba', 'Perşembe', 'Cuma', 'Haftalık',
    ])
    const [, ayse, veli] = within(table).getAllByRole('row')
    const ayseCells = within(ayse!).getAllByRole('cell')
    expect(within(ayse!).getByRole('rowheader')).toHaveTextContent('Dr. Öğr. Üyesi Ayşe Kaya')
    expect(within(ayseCells[0]!).getAllByRole('listitem').map((li) => li.textContent)).toEqual(['10:00–11:00', '14:00–14:40'])
    expect(ayseCells[1]).toHaveTextContent('—')
    expect(ayseCells[4]).toHaveTextContent('09:00–10:00')
    expect(ayseCells[5]).toHaveTextContent('2 sa 20 dk')
    expect(within(veli!).getByText('Girilmedi')).toBeInTheDocument()
  })

  it('switches term and downloads Excel and PDF of the selected term', async () => {
    const calls = mockFetch({
      ...departmentSession,
      'GET /api/department/availability': ({ query }) =>
        query.get('season') === 'Spring'
          ? {
              status: 200,
              body: data({ season: 'Spring', termLabel: '2026–2027 Bahar', advisors: data().advisors.map((a) => ({ ...a, windows: [], weeklyMinutes: 0 })) }),
            }
          : { status: 200, body: data() },
      'GET /api/department/availability/export': () => ({ status: 200, body: 'dosya' }),
    })
    const u = userEvent.setup()
    renderApp('/gorusme-saatleri')

    const termSelect = await screen.findByLabelText('Dönem')
    expect(termSelect).toHaveValue('2026-2027|Fall')
    await u.selectOptions(termSelect, '2026-2027|Spring')
    expect(await screen.findByText('Bilgisayar Mühendisliği · 2026–2027 Bahar · 2 danışman')).toBeInTheDocument()
    expect(screen.getByRole('alert')).toHaveTextContent('2 danışman 2026–2027 Bahar dönemi için')

    await u.click(screen.getByRole('button', { name: "Excel'e aktar" }))
    await waitFor(() => expect(saved).toEqual(['gorusme-saatleri-2026-2027-bahar.xlsx']))
    await u.click(screen.getByRole('button', { name: 'PDF indir' }))
    await waitFor(() => expect(saved).toEqual(['gorusme-saatleri-2026-2027-bahar.xlsx', 'gorusme-saatleri-2026-2027-bahar.pdf']))

    const exports = calls.filter((c) => c.key === 'GET /api/department/availability/export')
    expect(exports.map((c) => [c.query.get('format'), c.query.get('academicYear'), c.query.get('season')])).toEqual([
      ['xlsx', '2026-2027', 'Spring'],
      ['pdf', '2026-2027', 'Spring'],
    ])
  })

  it('is not available to advisors', async () => {
    mockFetch({ 'POST /api/auth/refresh': () => ({ status: 200, body: session() }) })

    renderApp('/gorusme-saatleri')

    await waitFor(() => expect(screen.queryByRole('heading', { name: 'Görüşme saatleri' })).not.toBeInTheDocument())
    expect(screen.queryByRole('link', { name: 'Görüşme saatleri' })).not.toBeInTheDocument()
  })
})
