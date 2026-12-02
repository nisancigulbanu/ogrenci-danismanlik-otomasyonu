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
    ...overrides,
  }
}

const newStudent = student({ id: 2, studentNumber: '260201041', firstName: 'Yeni', lastName: 'Öğrenci', classYear: 1, assignment: null })
const inactiveAdvisorStudent = student({
  id: 3,
  studentNumber: '230201078',
  firstName: 'Can',
  lastName: 'Öztürk',
  assignment: { ...student().assignment!, advisorId: 3, advisorName: 'Prof. Dr. Emekli Hoca', advisorIsActive: false },
})

function list(items: AssignmentStudent[], summary = { totalStudents: 30, unassigned: 1, inactiveAdvisor: 1 }): AssignmentStudentList {
  return { items, totalCount: items.length, page: 1, pageSize: 20, summary }
}

const baseHandlers = {
  ...adminSession,
  'GET /api/advisors': () => ({ status: 200, body: { items: advisors, totalCount: advisors.length, page: 1, pageSize: 100 } }),
  'GET /api/advisor-assignments/students': () => ({ status: 200, body: list([student(), newStudent, inactiveAdvisorStudent]) }),
}

describe('Danışman atamaları ekranı (salt okunur, 6.2)', () => {
  it('shows assignments read only with text badges, the summary and that assignments come from OBİS', async () => {
    const calls = mockFetch(baseHandlers)

    renderApp('/danisman-atama')

    expect(await screen.findByRole('heading', { name: 'Danışman atamaları' })).toBeInTheDocument()
    expect(await screen.findByText('Bölümünüzdeki 30 öğrenci · 1 öğrencinin danışmanı yok')).toBeInTheDocument()
    expect(screen.getByText(/Danışman atamaları OBİS'ten gelir/)).toBeInTheDocument()
    const newRow = screen.getByText('Yeni Öğrenci').closest('tr')!
    expect(within(newRow).getByText('Danışman yok')).toBeInTheDocument()
    expect(within(screen.getByText('Can Öztürk').closest('tr')!).getByText('Danışman pasif')).toBeInTheDocument()
    expect(screen.getByRole('alert')).toHaveTextContent("1 öğrencinin danışmanı OBİS'te pasif; OBİS'te yeni danışman atanmalı")

    // Atama yapılamaz: seçim kutusu, "Ata"/"Değiştir" ve toplu atama düğmesi yok; yazan istek atılmaz
    expect(screen.queryByRole('checkbox', { name: /Seç:/ })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /^(Ata|Değiştir)/ })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Danışmana ata' })).not.toBeInTheDocument()
    expect(within(newRow).getAllByRole('button').map((b) => b.textContent)).toEqual(['Geçmiş: Yeni Öğrenci'])
    expect(calls.some((c) => !c.key.startsWith('GET ') && c.key !== 'POST /api/auth/refresh')).toBe(false)
  })

  it('sends filters to the API and the alert link opens the inactive advisor filter', async () => {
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
    // Pasif danışman da filtre seçeneklerinde (pasif) etiketiyle yer alır; "OBİS'ten farklı" filtresi yok
    expect(screen.getByRole('option', { name: 'Prof. Dr. Emekli Hoca (pasif)' })).toBeInTheDocument()
    expect(screen.queryByRole('option', { name: "OBİS'ten farklı" })).not.toBeInTheDocument()

    await userEvent.selectOptions(screen.getByLabelText('Atama durumu'), '')
    await userEvent.click(await screen.findByRole('button', { name: 'Göster' }))
    await waitFor(() => {
      const last = calls.filter((c) => c.key === 'GET /api/advisor-assignments/students').at(-1)!.query
      expect(last.get('state')).toBe('InactiveAdvisor')
    })
  })

  it('can include graduated and inactive students', async () => {
    mockFetch({
      ...baseHandlers,
      'GET /api/advisor-assignments/students': () => ({
        status: 200,
        body: list([student({ id: 9, firstName: 'Mezun', lastName: 'Öğrenci', status: 'Graduated', assignment: null })]),
      }),
    })
    renderApp('/danisman-atama?pasif=1')

    expect(await screen.findByText('Mezun Öğrenci')).toBeInTheDocument()
    expect(screen.getByRole('checkbox', { name: 'Mezun ve pasif öğrencileri de göster' })).toBeChecked()
  })

  it('shows assignment history with the active assignment first and old manual assignments marked', async () => {
    mockFetch({
      ...baseHandlers,
      'GET /api/students/3/advisor-assignments': () => ({
        status: 200,
        body: {
          studentId: 3,
          studentNumber: '230201078',
          fullName: 'Can Öztürk',
          items: [
            { id: 3, advisorId: 3, advisorName: 'Prof. Dr. Emekli Hoca', startDate: '2026-11-20', endDate: null, source: 'Obis', note: null, isActive: true },
            { id: 2, advisorId: 2, advisorName: 'Doç. Dr. Ali Demir', startDate: '2026-11-10', endDate: '2026-11-20', source: 'Manual', note: 'Danışman izinde', isActive: false },
          ],
        },
      }),
    })
    renderApp('/danisman-atama')
    await userEvent.click(await screen.findByRole('button', { name: 'Geçmiş: Can Öztürk' }))

    const dialog = await screen.findByRole('dialog', { name: 'Atama geçmişi · Can Öztürk' })
    const items = within(dialog).getAllByRole('listitem')
    expect(items[0]).toHaveTextContent('Prof. Dr. Emekli Hoca')
    expect(items[0]).toHaveTextContent('Aktif')
    expect(items[0]).toHaveTextContent('20 Kas 2026 – devam ediyor')
    expect(items[0]).toHaveTextContent('OBS')
    expect(items[1]).toHaveTextContent('10 Kas 2026 – 20 Kas 2026')
    expect(items[1]).toHaveTextContent('Elle (eski)')
    expect(items[1]).toHaveTextContent('Danışman izinde')
  })

  it('is not available to advisors', async () => {
    mockFetch({ 'POST /api/auth/refresh': () => ({ status: 200, body: session() }) })

    renderApp('/danisman-atama')

    expect(await screen.findByText('Erişim yok')).toBeInTheDocument()
  })
})
