import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import type { AdvisorListItem, AssignmentStudent, AssignmentStudentList } from '../../api/types'
import { mockFetch, renderApp, session, user } from '../../test/utils'

const adminSession = {
  'POST /api/auth/refresh': () => ({
    status: 200,
    body: session(
      user({
        userName: 'bolum.admin',
        displayName: 'Bölüm Yetkilisi',
        roles: ['DepartmentAdmin'],
        advisorId: null,
        departmentId: 1,
      }),
    ),
  }),
}

function advisor(overrides: Partial<AdvisorListItem> = {}): AdvisorListItem {
  return {
    id: 1,
    staffCode: 'P1001',
    title: 'Dr. Öğr. Üyesi',
    firstName: 'Ayşe',
    lastName: 'Kaya',
    email: 'ayse.kaya@ornek.edu.tr',
    isActive: true,
    activeStudentCount: 24,
    ...overrides,
  }
}

const advisors = [
  advisor(),
  advisor({ id: 2, staffCode: 'P1002', title: 'Doç. Dr.', firstName: 'Ali', lastName: 'Demir', activeStudentCount: 18 }),
  advisor({ id: 3, staffCode: 'P1003', title: 'Prof. Dr.', firstName: 'Emekli', lastName: 'Hoca', isActive: false, activeStudentCount: 1 }),
]

function student(overrides: Partial<AssignmentStudent> = {}): AssignmentStudent {
  return {
    id: 1,
    studentNumber: '220201034',
    firstName: 'Mehmet',
    lastName: 'Yılmaz',
    classYear: 3,
    status: 'Active',
    isActive: true,
    assignment: {
      assignmentId: 10,
      advisorId: 1,
      advisorName: 'Dr. Öğr. Üyesi Ayşe Kaya',
      advisorIsActive: true,
      startDate: '2022-09-01',
      source: 'Obis',
    },
    obisAdvisorName: null,
    canAssign: true,
    ...overrides,
  }
}

const newStudent = student({ id: 2, studentNumber: '260201041', firstName: 'Yeni', lastName: 'Öğrenci', classYear: 1, assignment: null })
const mismatched = student({
  id: 3,
  studentNumber: '230201078',
  firstName: 'Can',
  lastName: 'Öztürk',
  assignment: { ...student().assignment!, advisorId: 2, advisorName: 'Doç. Dr. Ali Demir', source: 'Manual', startDate: '2026-11-10' },
  obisAdvisorName: 'Dr. Öğr. Üyesi Ayşe Kaya',
})

function list(items: AssignmentStudent[], summary = { totalStudents: 30, unassigned: 1, inactiveAdvisor: 0, obisMismatch: 1 }): AssignmentStudentList {
  return { items, totalCount: items.length, page: 1, pageSize: 20, summary }
}

const baseHandlers = {
  ...adminSession,
  'GET /api/advisors': () => ({ status: 200, body: { items: advisors, totalCount: advisors.length, page: 1, pageSize: 100 } }),
  'GET /api/advisor-assignments/students': () => ({ status: 200, body: list([student(), newStudent, mismatched]) }),
}

describe('Danışman atama ekranı', () => {
  it('shows assignment state with text badges and the summary', async () => {
    mockFetch(baseHandlers)

    renderApp('/danisman-atama')

    expect(await screen.findByText('Bölümünüzdeki 30 öğrenci · 1 öğrencinin danışmanı yok')).toBeInTheDocument()
    const newRow = screen.getByText('Yeni Öğrenci').closest('tr')!
    expect(within(newRow).getByText('Danışman yok')).toBeInTheDocument()
    expect(within(newRow).getByRole('button', { name: 'Ata: Yeni Öğrenci' })).toBeInTheDocument()

    const canRow = screen.getByText('Can Öztürk').closest('tr')!
    expect(within(canRow).getByText("OBİS'ten farklı")).toBeInTheDocument()
    expect(canRow).toHaveTextContent("OBİS'te: Dr. Öğr. Üyesi Ayşe Kaya")
    expect(within(canRow).getByText('Elle')).toBeInTheDocument()
    expect(within(screen.getByText('Mehmet Yılmaz').closest('tr')!).getByText('OBS')).toBeInTheDocument()
    expect(screen.getByRole('alert')).toHaveTextContent('OBİS ile uyuşmayan 1 atama var')
  })

  it('sends filters to the API and the alert link opens the mismatch filter', async () => {
    const calls = mockFetch(baseHandlers)
    renderApp('/danisman-atama')
    await screen.findByText('Can Öztürk')

    await userEvent.selectOptions(screen.getByLabelText('Atama durumu'), 'danismani-yok')
    await userEvent.selectOptions(screen.getByLabelText('Danışman'), '2')
    await waitFor(() => {
      const last = calls.filter((c) => c.key === 'GET /api/advisor-assignments/students').at(-1)!.query
      expect(last.get('state')).toBe('Unassigned')
      expect(last.get('advisorId')).toBe('2')
    })
    // Pasif danışman da filtre seçeneklerinde (pasif) etiketiyle yer alır
    expect(screen.getByRole('option', { name: 'Prof. Dr. Emekli Hoca (pasif)' })).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Göster' }))
    await waitFor(() => {
      const last = calls.filter((c) => c.key === 'GET /api/advisor-assignments/students').at(-1)!.query
      expect(last.get('state')).toBe('ObisMismatch')
    })
  })

  it('assigns selected students in bulk and shows the result', async () => {
    let assignBody: unknown
    let listCalls = 0
    mockFetch({
      ...baseHandlers,
      'GET /api/advisor-assignments/students': () => {
        listCalls++
        return { status: 200, body: list([student(), newStudent, mismatched]) }
      },
      'POST /api/advisor-assignments': ({ body }) => {
        assignBody = body
        return { status: 200, body: { assigned: 2, unchanged: 0 } }
      },
    })
    renderApp('/danisman-atama')
    await screen.findByText('Mehmet Yılmaz')

    await userEvent.click(screen.getByRole('checkbox', { name: 'Seç: Mehmet Yılmaz' }))
    await userEvent.click(screen.getByRole('checkbox', { name: 'Seç: Yeni Öğrenci' }))
    expect(screen.getByText('2 öğrenci seçildi')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Danışmana ata' }))

    const dialog = await screen.findByRole('dialog', { name: 'Danışmana ata' })
    expect(within(dialog).getByText('Seçilen öğrenciler (2)')).toBeInTheDocument()
    // Pasif danışman atama seçeneklerinde yok; mevcut öğrenci sayıları görünür
    expect(within(dialog).queryByRole('option', { name: /Emekli/ })).not.toBeInTheDocument()
    await userEvent.selectOptions(within(dialog).getByLabelText('Danışman'), '2')
    expect(within(dialog).getByRole('option', { name: 'Doç. Dr. Ali Demir — 18 öğrenci' })).toBeInTheDocument()
    expect(within(dialog).getByRole('status')).toHaveTextContent('1 öğrencinin mevcut ataması kapatılacak')
    await userEvent.type(within(dialog).getByLabelText('Not'), 'Danışman değişikliği')
    const callsBefore = listCalls
    await userEvent.click(within(dialog).getByRole('button', { name: 'Ata' }))

    expect(await screen.findByText('Atama tamamlandı: 2 öğrenci → Doç. Dr. Ali Demir.')).toBeInTheDocument()
    expect(assignBody).toEqual({ studentIds: [1, 2], advisorId: 2, note: 'Danışman değişikliği' })
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(screen.queryByText('2 öğrenci seçildi')).not.toBeInTheDocument()   // seçim temizlendi
    await waitFor(() => expect(listCalls).toBeGreaterThan(callsBefore))       // liste yenilendi
  })

  it('requires an advisor and shows server errors in the dialog', async () => {
    mockFetch({
      ...baseHandlers,
      'POST /api/advisor-assignments': () => ({
        status: 400,
        body: { title: 'Mezun, ilişiği kesilmiş veya OBİS\'te pasif öğrencilere danışman atanamaz: 260201041. Hiçbir atama yapılmadı.' },
      }),
    })
    renderApp('/danisman-atama')
    await userEvent.click(await screen.findByRole('button', { name: 'Ata: Yeni Öğrenci' }))
    const dialog = await screen.findByRole('dialog', { name: 'Danışmana ata' })

    await userEvent.click(within(dialog).getByRole('button', { name: 'Ata' }))
    expect(within(dialog).getByText('Bir danışman seçin.')).toBeInTheDocument()

    await userEvent.selectOptions(within(dialog).getByLabelText('Danışman'), '1')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Ata' }))
    expect(await within(dialog).findByRole('alert')).toHaveTextContent('Hiçbir atama yapılmadı.')
  })

  it('disables selection for students who cannot be assigned', async () => {
    mockFetch({
      ...baseHandlers,
      'GET /api/advisor-assignments/students': () => ({
        status: 200,
        body: list([student({ id: 9, firstName: 'Mezun', lastName: 'Öğrenci', status: 'Graduated', assignment: null, canAssign: false })]),
      }),
    })
    renderApp('/danisman-atama?pasif=1')

    expect(await screen.findByRole('checkbox', { name: 'Seç: Mezun Öğrenci' })).toBeDisabled()
    expect(screen.queryByRole('button', { name: 'Ata: Mezun Öğrenci' })).not.toBeInTheDocument()
    expect(screen.getByRole('checkbox', { name: 'Mezun ve pasif öğrencileri de göster' })).toBeChecked()
  })

  it('shows assignment history with the active assignment first', async () => {
    mockFetch({
      ...baseHandlers,
      'GET /api/students/3/advisor-assignments': () => ({
        status: 200,
        body: {
          studentId: 3,
          studentNumber: '230201078',
          fullName: 'Can Öztürk',
          items: [
            { id: 2, advisorId: 2, advisorName: 'Doç. Dr. Ali Demir', startDate: '2026-11-10', endDate: null, source: 'Manual', note: 'Danışman izinde', isActive: true },
            { id: 1, advisorId: 1, advisorName: 'Dr. Öğr. Üyesi Ayşe Kaya', startDate: '2023-09-01', endDate: '2026-11-10', source: 'Obis', note: null, isActive: false },
          ],
        },
      }),
    })
    renderApp('/danisman-atama')
    await userEvent.click(await screen.findByRole('button', { name: 'Geçmiş: Can Öztürk' }))

    const dialog = await screen.findByRole('dialog', { name: 'Atama geçmişi · Can Öztürk' })
    const items = within(dialog).getAllByRole('listitem')
    expect(items[0]).toHaveTextContent('Doç. Dr. Ali Demir')
    expect(items[0]).toHaveTextContent('Aktif')
    expect(items[0]).toHaveTextContent('10 Kas 2026 – devam ediyor')
    expect(items[0]).toHaveTextContent('Danışman izinde')
    expect(items[1]).toHaveTextContent('1 Eyl 2023 – 10 Kas 2026')
    expect(items[1]).toHaveTextContent('OBS')
  })

  it('is not available to advisors', async () => {
    mockFetch({ 'POST /api/auth/refresh': () => ({ status: 200, body: session() }) })

    renderApp('/danisman-atama')

    expect(await screen.findByText('Erişim yok')).toBeInTheDocument()
  })
})
