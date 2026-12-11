import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { CurrentTerm, MeetingNoteList, StudentDetail, StudentPage } from '../../api/types'
import { defaultMeetingExportRange, meetingExportDates, meetingExportRangeOptions } from '../../lib/meetingExport'
import { emptyAppointmentsHandler, emptyDocumentsHandler, mockFetch, renderApp, session, user } from '../../test/utils'

const advisorSession = { 'POST /api/auth/refresh': () => ({ status: 200, body: session() }) }
const departmentSession = {
  'POST /api/auth/refresh': () => ({
    status: 200,
    body: session(user({ userName: 'bolum.admin', displayName: 'Bölüm Yetkilisi', roles: ['DepartmentAdmin'], advisorId: null, departmentId: 1 })),
  }),
}

const term: CurrentTerm = {
  academicYear: '2026-2027',
  season: 'Fall',
  label: '2026 Güz',
  startDate: '2026-09-21',
  endDate: '2027-01-29',
  isInSession: true,
}
const withTerm = { 'GET /api/terms/current': () => ({ status: 200, body: term }) }

const page: StudentPage = {
  items: [
    {
      id: 1,
      studentNumber: '220201034',
      firstName: 'Mehmet',
      lastName: 'Yılmaz',
      classYear: 3,
      status: 'Active',
      isActive: true,
      canGraduate: false,
      gpa: 3.4,
      totalEcts: 128,
      advisorName: null,
      lastMeetingDate: null,
      requiresAttention: false,
      gpaAtRisk: false,
      graduationEcts: 240,
      formStatus: 'Submitted',
      formPercent: 100,
      scholarshipScore: 72,
      needsMealScholarship: false,
    },
  ],
  totalCount: 12,
  page: 1,
  pageSize: 20,
}

const detail: StudentDetail = {
  id: 1,
  studentNumber: '220201034',
  firstName: 'Mehmet',
  lastName: 'Yılmaz',
  departmentName: 'Bilgisayar Mühendisliği',
  facultyName: 'Mühendislik Fakültesi',
  classYear: 3,
  status: 'Active',
  isActive: true,
  email: '220201034@ogr.ornek.edu.tr',
  enrolledOn: '2022-09-01',
  educationType: 'Day',
  canGraduate: false,
  hasDisciplinaryPenalty: false,
  exceedsNormalDuration: false,
  gpa: 1.84,
  lastTermGpa: 1.62,
  gpaRiskThreshold: 2,
  totalEcts: 128,
  graduationEcts: 240,
  currentTermEcts: 0,
  currentTermLabel: null,
  termResults: [],
  advisor: null,
  obisLastSyncedAt: null,
  consentStatus: 'Given',
}

function notes(count: number, canCreate = true): MeetingNoteList {
  return {
    items: Array.from({ length: count }, (_, i) => ({
      id: i + 1,
      studentId: 1,
      meetingDate: '2026-10-14',
      meetingType: 'InPerson' as const,
      topic: 'AcademicStatus' as const,
      summary: `Görüşme ${i + 1}`,
      decision: null,
      nextStep: null,
      isSharedWithStudent: false,
      requiresFollowUp: false,
      followUpReason: null,
      nextMeetingDate: null,
      advisorName: 'Dr. Öğr. Üyesi Ayşe Kaya',
      isByFormerAdvisor: false,
      createdAt: '2026-10-14T09:00:00Z',
      updatedAt: null,
      canEdit: canCreate,
      canDelete: false,
      discussedAlertIds: [],
    })),
    totalCount: count,
    page: 1,
    pageSize: 10,
    canCreate,
  }
}

const detailHandlers = (list: MeetingNoteList) => ({
  'GET /api/students/1': () => ({ status: 200, body: detail }),
  'GET /api/students/1/meeting-notes': () => ({ status: 200, body: list }),
  'GET /api/students/1/alerts': () => ({ status: 200, body: { items: [], followUp: null, gpaThreshold: 2 } }),
  ...emptyDocumentsHandler,
  ...emptyAppointmentsHandler,
})

const saved: string[] = []
beforeEach(() => {
  saved.length = 0
  vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: vi.fn(() => 'blob:sahte'), revokeObjectURL: vi.fn() }))
  vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
    saved.push(this.download)
  })
})

describe('görüşmeler Excel: tarih aralığı (8.4)', () => {
  const now = new Date(2026, 11, 6)

  it('defaults to the current term and falls back to the last 12 months', () => {
    expect(defaultMeetingExportRange(term)).toBe('term')
    expect(defaultMeetingExportRange(null)).toBe('year')
    expect(meetingExportRangeOptions(term).map((o) => o.label)).toEqual(['Bu dönem (2026 Güz)', 'Son 12 ay', 'Tümü', 'Tarih aralığı'])
    expect(meetingExportRangeOptions(null).map((o) => o.value)).toEqual(['year', 'all', 'custom'])
  })

  it('turns the choice into from/to dates', () => {
    expect(meetingExportDates('term', term, {}, now)).toEqual({ dates: { from: '2026-09-21', to: '2027-01-29' } })
    expect(meetingExportDates('year', term, {}, now)).toEqual({ dates: { from: '2025-12-06', to: '2026-12-06' } })
    expect(meetingExportDates('all', term, {}, now)).toEqual({ dates: {} })
    expect(meetingExportDates('custom', term, { from: '2026-10-01', to: '' }, now)).toEqual({ dates: { from: '2026-10-01', to: undefined } })
    expect(meetingExportDates('custom', term, { from: '2026-10-10', to: '2026-10-01' }, now)).toEqual({
      error: 'Başlangıç tarihi bitiş tarihinden sonra olamaz.',
    })
  })
})

describe('görüşmeler Excel: öğrenci listesi (8.4)', () => {
  it('exports the meetings of the filtered students for the current term', async () => {
    const calls = mockFetch({
      ...advisorSession,
      ...withTerm,
      'GET /api/students': () => ({ status: 200, body: page }),
      'GET /api/students/meeting-notes/export': () => ({ status: 200, body: 'xlsx' }),
    })
    const u = userEvent.setup()
    renderApp('/ogrencilerim?sinif=3&k=gpa:gt:3.3')

    await u.click(await screen.findByRole('button', { name: "Görüşmeleri Excel'e aktar" }))
    const dialog = await screen.findByRole('dialog', { name: "Görüşmeleri Excel'e aktar" })
    expect(within(dialog).getByText('Ekrandaki filtrelere uyan 12 öğrencinin görüşmeleri aktarılır.')).toBeInTheDocument()
    expect(within(dialog).getByText(/metinleri de bulunur/)).toBeInTheDocument()
    await waitFor(() => expect(within(dialog).getByLabelText('Tarih aralığı')).toHaveValue('term'))
    await u.click(within(dialog).getByRole('button', { name: 'İndir' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    const query = calls.find((c) => c.key === 'GET /api/students/meeting-notes/export')!.query
    expect(query.get('classYear')).toBe('3')
    expect(query.getAll('c')).toEqual(['gpa:gt:3.3'])
    expect([query.get('from'), query.get('to')]).toEqual(['2026-09-21', '2027-01-29'])
    expect(query.has('page')).toBe(false)
    expect(saved[0]).toMatch(/^gorusmeler-\d{4}-\d{2}-\d{2}\.xlsx$/)
  })

  it('uses the last 12 months when no term is defined, and a custom range when chosen', async () => {
    const calls = mockFetch({
      ...advisorSession,
      'GET /api/students': () => ({ status: 200, body: page }),
      'GET /api/students/meeting-notes/export': () => ({ status: 200, body: 'xlsx' }),
    })
    const u = userEvent.setup()
    renderApp('/ogrencilerim')

    await u.click(await screen.findByRole('button', { name: "Görüşmeleri Excel'e aktar" }))
    const dialog = await screen.findByRole('dialog')
    await waitFor(() => expect(within(dialog).getByLabelText('Tarih aralığı')).toHaveValue('year'))
    expect(within(dialog).queryByRole('option', { name: /Bu dönem/ })).not.toBeInTheDocument()

    await u.selectOptions(within(dialog).getByLabelText('Tarih aralığı'), 'Tarih aralığı')
    await u.type(within(dialog).getByLabelText('Başlangıç'), '2026-10-10')
    await u.type(within(dialog).getByLabelText('Bitiş'), '2026-10-01')
    await u.click(within(dialog).getByRole('button', { name: 'İndir' }))
    expect(within(dialog).getByText('Başlangıç tarihi bitiş tarihinden sonra olamaz.')).toBeInTheDocument()
    expect(calls.some((c) => c.key === 'GET /api/students/meeting-notes/export')).toBe(false)

    await u.clear(within(dialog).getByLabelText('Bitiş'))
    await u.type(within(dialog).getByLabelText('Bitiş'), '2026-11-30')
    await u.click(within(dialog).getByRole('button', { name: 'İndir' }))
    await waitFor(() => expect(calls.some((c) => c.key === 'GET /api/students/meeting-notes/export')).toBe(true))
    const query = calls.find((c) => c.key === 'GET /api/students/meeting-notes/export')!.query
    expect([query.get('from'), query.get('to')]).toEqual(['2026-10-10', '2026-11-30'])
  })

  it('shows the server message and keeps the dialog open', async () => {
    mockFetch({
      ...advisorSession,
      'GET /api/students': () => ({ status: 200, body: page }),
      'GET /api/students/meeting-notes/export': () => ({
        status: 400,
        body: { title: 'Çok fazla görüşme var; tarih aralığını ya da filtreleri daraltın.', status: 400 },
      }),
    })
    const u = userEvent.setup()
    renderApp('/ogrencilerim')

    await u.click(await screen.findByRole('button', { name: "Görüşmeleri Excel'e aktar" }))
    const dialog = await screen.findByRole('dialog')
    await u.selectOptions(within(dialog).getByLabelText('Tarih aralığı'), 'Tümü')
    await u.click(within(dialog).getByRole('button', { name: 'İndir' }))

    expect(await within(dialog).findByText('Çok fazla görüşme var; tarih aralığını ya da filtreleri daraltın.')).toBeInTheDocument()
    expect(saved).toEqual([])
  })

  it('is disabled when the list is empty', async () => {
    mockFetch({ ...advisorSession, 'GET /api/students': () => ({ status: 200, body: { ...page, items: [], totalCount: 0 } }) })
    renderApp('/ogrencilerim')

    await waitFor(() => expect(screen.getByRole('button', { name: "Görüşmeleri Excel'e aktar" })).toBeDisabled())
  })
})

describe('görüşmeler Excel: öğrenci detayı (8.4)', () => {
  it("exports one student's meetings from the notes card", async () => {
    const calls = mockFetch({
      ...advisorSession,
      ...withTerm,
      ...detailHandlers(notes(2)),
      'GET /api/students/1/meeting-notes/export': () => ({ status: 200, body: 'xlsx' }),
    })
    const u = userEvent.setup()
    renderApp('/ogrencilerim/1')

    await screen.findByText('Görüşme 1')
    await u.click(screen.getByRole('button', { name: "Excel'e aktar" }))
    const dialog = await screen.findByRole('dialog', { name: "Görüşmeleri Excel'e aktar" })
    expect(within(dialog).getByText('Bu öğrencinin görüşmeleri aktarılır.')).toBeInTheDocument()
    await waitFor(() => expect(within(dialog).getByLabelText('Tarih aralığı')).toHaveValue('term'))
    await u.selectOptions(within(dialog).getByLabelText('Tarih aralığı'), 'Tümü')
    await u.click(within(dialog).getByRole('button', { name: 'İndir' }))

    await waitFor(() => expect(calls.some((c) => c.key === 'GET /api/students/1/meeting-notes/export')).toBe(true))
    const query = calls.find((c) => c.key === 'GET /api/students/1/meeting-notes/export')!.query
    expect(query.has('from') || query.has('to')).toBe(false)
    await waitFor(() => expect(saved[0]).toMatch(/^gorusmeler-220201034-\d{4}-\d{2}-\d{2}\.xlsx$/))
  })

  it('is available to the department head (read only) and hidden when there are no notes', async () => {
    mockFetch({ ...departmentSession, ...detailHandlers(notes(1, false)) })
    renderApp('/ogrenciler/1')

    await screen.findByText('Görüşme 1')
    expect(screen.getByRole('button', { name: "Excel'e aktar" })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Not ekle/ })).not.toBeInTheDocument()
  })

  it('has no export button when the student has no notes', async () => {
    mockFetch({ ...advisorSession, ...detailHandlers(notes(0)) })
    renderApp('/ogrencilerim/1')

    await screen.findByText(/Henüz görüşme notu yok/)
    expect(screen.queryByRole('button', { name: "Excel'e aktar" })).not.toBeInTheDocument()
  })
})
