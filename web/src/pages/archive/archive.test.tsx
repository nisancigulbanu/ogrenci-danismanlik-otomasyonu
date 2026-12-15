import { fireEvent, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import type { ArchivedStudentDetail, ArchivedStudentItem } from '../../api/types'
import { mockFetch, renderApp, session, user } from '../../test/utils'

const advisorSession = { 'POST /api/auth/refresh': () => ({ status: 200, body: session() }) }
const departmentSession = {
  'POST /api/auth/refresh': () => ({
    status: 200,
    body: session(user({ roles: ['DepartmentAdmin'], displayName: 'Bölüm Başkanı', advisorId: null, departmentId: 1 })),
  }),
}

const summary = {
  status: 200,
  body: {
    terms: [{ academicYear: '2026-2027', season: 'Fall', label: '2026-2027 Güz', startDate: '2026-09-14', endDate: '2027-01-15' }],
    activeStudentCount: 5,
    meetingNoteCount: 8,
    documentCount: 4,
    closedUnarchivedCategoryCount: 1,
    formerStudents: [],
  },
}

const elif: ArchivedStudentItem = {
  id: 7,
  studentNumber: '190201001',
  fullName: 'Elif Demir',
  status: 'Graduated',
  removedFromObis: false,
  classYear: 4,
  gpa: 3.12,
  lastAdvisorName: 'Dr. Öğr. Üyesi Ayşe Kaya',
  leftOn: '2026-07-01',
}

const page = (items: ArchivedStudentItem[]) => ({ status: 200, body: { items, totalCount: items.length, page: 1, pageSize: 20 } })

const detail: ArchivedStudentDetail = {
  student: elif,
  departmentName: 'Bilgisayar Mühendisliği',
  email: '190201001@ogr.selcuk.edu.tr',
  enrolledOn: '2019-09-01',
  totalEcts: 240,
  ownNotesOnly: true,
  assignments: [{ advisorName: 'Dr. Öğr. Üyesi Ayşe Kaya', startDate: '2019-09-01', endDate: '2026-07-01' }],
  meetingNotes: [
    {
      id: 1,
      meetingDate: '2026-05-10',
      meetingType: 'InPerson',
      topic: 'Career',
      topicTitle: null,
      summary: 'Mezuniyet sonrası planlar konuşuldu.',
      decision: 'Staj yerine başvuracak.',
      nextStep: null,
      author: 'Dr. Öğr. Üyesi Ayşe Kaya',
    },
  ],
  documents: [
    {
      id: 3,
      type: 'Category',
      categoryName: 'Mezuniyet formu',
      originalFileName: 'mezuniyet.pdf',
      sizeBytes: 2048,
      status: 'Reviewed',
      uploadedAt: '2026-06-01T09:00:00Z',
    },
  ],
}

describe('Arşiv (Salı revizyonu, madde 2)', () => {
  it('is in the advisor menu and lists former students read only', async () => {
    const calls = mockFetch({
      ...advisorSession,
      'GET /api/archive/students': () => page([elif]),
      'GET /api/archive/summary': () => summary,
    })
    renderApp('/arsiv')

    expect(await screen.findByRole('link', { name: 'Arşiv' })).toHaveAttribute('href', '/arsiv')
    const table = await screen.findByRole('table')
    expect(within(table).getByText('Elif Demir')).toBeInTheDocument()
    expect(within(table).getByText('Mezun')).toBeInTheDocument()
    expect(within(table).getByText('Eski öğrencim')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Elif Demir kaydını görüntüle' })).toHaveAttribute('href', '/arsiv/7')

    await userEvent.selectOptions(screen.getByLabelText('Durum (OBS)'), 'kaydi-silinmis')
    await vi.waitFor(() => expect(calls.filter((c) => c.key === 'GET /api/archive/students').at(-1)!.query.get('status')).toBe('Withdrawn'))
  })

  it('keeps the zip download as the official backup', async () => {
    const calls = mockFetch({
      ...advisorSession,
      'GET /api/archive/students': () => page([]),
      'GET /api/archive/summary': () => summary,
      'GET /api/archive/export': () => ({ status: 200, body: 'zip' }),
      'POST /api/archive/archive-closed-categories': () => ({ status: 200, body: { archivedCount: 1 } }),
    })
    renderApp('/arsiv')

    expect(await screen.findByText(/Arşivde öğrenci yok/)).toBeInTheDocument()
    const backup = (await screen.findByRole('heading', { name: 'Resmi yedek (ZIP)' })).closest('section')!
    expect(await within(backup).findByText(/5 öğrenci · 8 görüşme notu · 4 belge/)).toBeInTheDocument()

    fireEvent.click(within(backup).getByRole('button', { name: 'Resmi yedek indir' }))
    await vi.waitFor(() => expect(calls.some((c) => c.key === 'GET /api/archive/export')).toBe(true))
    expect(await within(backup).findByText('Resmi yedek ZIP dosyası olarak indirildi.')).toBeInTheDocument()

    fireEvent.click(within(backup).getByRole('button', { name: 'Kapanmış kategorileri arşive kaldır (1)' }))
    await vi.waitFor(() => expect(calls.some((c) => c.key === 'POST /api/archive/archive-closed-categories')).toBe(true))
  })

  it('shows the archived record without any edit actions', async () => {
    mockFetch({ ...advisorSession, 'GET /api/archive/students/7': () => ({ status: 200, body: detail }) })
    renderApp('/arsiv/7')

    expect(await screen.findByText('Mezuniyet sonrası planlar konuşuldu.')).toBeInTheDocument()
    expect(screen.getByRole('note')).toHaveTextContent('salt okunurdur')
    expect(screen.getByText('Yalnızca sizin yazdığınız notlar gösterilir.')).toBeInTheDocument()
    expect(screen.getByText('Karar: Staj yerine başvuracak.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'mezuniyet.pdf dosyasını indir' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Not ekle|Yeni not|Düzenle/ })).not.toBeInTheDocument()
  })

  it('is in the department head menu with the last advisor column', async () => {
    mockFetch({
      ...departmentSession,
      'GET /api/archive/students': () => page([elif]),
      'GET /api/archive/summary': () => summary,
    })
    renderApp('/bolum-arsivi')

    expect(await screen.findByRole('link', { name: 'Arşiv' })).toHaveAttribute('href', '/bolum-arsivi')
    const table = await screen.findByRole('table')
    expect(within(table).getByText('Son danışman')).toBeInTheDocument()
    expect(within(table).getByText('Dr. Öğr. Üyesi Ayşe Kaya')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Elif Demir kaydını görüntüle' })).toHaveAttribute('href', '/bolum-arsivi/7')
  })
})
