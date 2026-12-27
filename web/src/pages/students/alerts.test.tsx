import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import type { DepartmentSettings, StudentAlert, StudentAlerts, StudentDetail, StudentListItem } from '../../api/types'
import { mockFetch, renderApp, session, user, emptyDocumentsHandler, emptyAppointmentsHandler } from '../../test/utils'

const advisorSession = { 'POST /api/auth/refresh': () => ({ status: 200, body: session() }) }
const adminSession = {
  'POST /api/auth/refresh': () => ({
    status: 200,
    body: session(user({ userName: 'bolum.admin', displayName: 'Bölüm Yetkilisi', roles: ['DepartmentAdmin'], advisorId: null, departmentId: 1 })),
  }),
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
  lastTermGpa: 2.3,
  gpaRiskThreshold: 2.5,
  totalEcts: 128,
  graduationEcts: 240,
  currentTermEcts: 0,
  currentTermLabel: null,
  termResults: [],
  advisor: null,
  obisLastSyncedAt: null,
  consentStatus: 'Given',
}

function alert(overrides: Partial<StudentAlert>): StudentAlert {
  return {
    id: 1,
    type: 'LowGpa',
    gpa: 1.84,
    createdAt: '2026-11-17T00:00:00Z',
    discussedAt: null,
    discussedMeetingDate: null,
    ...overrides,
  }
}

const alerts: StudentAlerts = {
  gpaThreshold: 2.5,
  followUp: { meetingNoteId: 7, meetingDate: '2026-10-14', nextMeetingDate: '2026-12-03', followUpReason: 'Ailevi sorunlar' },
  items: [alert({ id: 1 })],
}

function renderDetail(extra: Parameters<typeof mockFetch>[0] = {}) {
  const calls = mockFetch({
    ...advisorSession,
    'GET /api/students/1': () => ({ status: 200, body: detail }),
    'GET /api/students/1/meeting-notes': () => ({ status: 200, body: { items: [], totalCount: 0, page: 1, pageSize: 10, canCreate: true } }),
    'GET /api/students/1/alerts': () => ({ status: 200, body: alerts }),
    ...emptyDocumentsHandler,
    ...emptyAppointmentsHandler,
    ...extra,
  })
  renderApp('/ogrencilerim/1')
  return calls
}

describe('Uyarılar kartı', () => {
  it('shows alerts with text, discussed state and manual follow-up', async () => {
    renderDetail()

    const card = (await screen.findByRole('heading', { name: 'Uyarılar' })).closest('section')!
    await within(card).findByText('GANO 2.50 altına düştü')                     // eşik bölüm ayarından
    const items = within(card).getAllByRole('listitem')
    expect(items).toHaveLength(2)
    expect(items[0]).toHaveTextContent('GANO 1.84')
    expect(items[1]).toHaveTextContent('Takipte')
    expect(items[1]).toHaveTextContent('sonraki görüşme 3 Ara 2026')
    expect(items[1]).toHaveTextContent('Neden: Ailevi sorunlar')
    // Ders verisi kapsam dışı (5.9): devamsızlık, ders tekrarı ve eksik ders uyarısı yok
    expect(card).not.toHaveTextContent(/Devamsızlık|Ders tekrarı|zorunlu ders/)
    // GANO kutusu da sunucudaki eşiği kullanır: son dönem 2.30 < 2.50
    expect(screen.getByText('Son dönem').parentElement).toHaveTextContent('2.30 (2.50 altı)')
  })

  it('shows when an alert was discussed', async () => {
    renderDetail({
      'GET /api/students/1/alerts': () => ({
        status: 200,
        body: { ...alerts, followUp: null, items: [alert({ discussedAt: '2026-10-14T09:00:00Z', discussedMeetingDate: '2026-10-14' })] },
      }),
    })

    const card = (await screen.findByRole('heading', { name: 'Uyarılar' })).closest('section')!
    expect(await within(card).findByText(/görüşüldü \(14 Eki 2026\)/)).toBeInTheDocument()
  })

  it('shows an empty state', async () => {
    renderDetail({ 'GET /api/students/1/alerts': () => ({ status: 200, body: { items: [], followUp: null, gpaThreshold: 2 } }) })

    expect(await screen.findByText('Uyarı yok.')).toBeInTheDocument()
  })

  it('lets the advisor mark open alerts as discussed from the note dialog', async () => {
    let posted: unknown
    renderDetail({
      'POST /api/students/1/meeting-notes': ({ body }) => {
        posted = body
        return { status: 201, body: {} }
      },
    })
    await userEvent.click(await screen.findByRole('button', { name: /Not ekle/ }))
    const dialog = await screen.findByRole('dialog')

    const group = await within(dialog).findByRole('group', { name: 'Bu görüşmede konuşulan uyarılar' })
    // Görüşülmüş uyarı yeniden seçilemez; açık olanlar listelenir
    expect(within(group).getAllByRole('checkbox')).toHaveLength(1)
    await userEvent.click(within(group).getByLabelText('GANO 2.50 altına düştü — GANO 1.84'))
    await userEvent.type(within(dialog).getByLabelText(/Görüşme özeti/), 'Akademik durum konuşuldu.')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Notu kaydet' }))

    await waitFor(() => expect(posted).toMatchObject({ discussedAlertIds: [1] }))
  })
})

describe('Öğrencilerim listesi durum sütunu', () => {
  function item(overrides: Partial<StudentListItem>): StudentListItem {
    return {
      id: 1,
      studentNumber: '220201034',
      firstName: 'Mehmet',
      lastName: 'Yılmaz',
      classYear: 3,
      status: 'Active',
      isActive: true,
      canGraduate: false,
      gpa: 1.84,
      totalEcts: 128,
      advisorName: null,
      lastMeetingDate: null,
      requiresAttention: true,
      gpaAtRisk: true,
      graduationEcts: 240,
      ...overrides,
    }
  }

  it('shows Dikkat/Normal badges and filters by status', async () => {
    const calls = mockFetch({
      ...advisorSession,
      'GET /api/students': () => ({
        status: 200,
        body: { items: [item({}), item({ id: 2, firstName: 'Elif', lastName: 'Işık', requiresAttention: false, gpaAtRisk: false })], totalCount: 2, page: 1, pageSize: 20 },
      }),
    })
    renderApp('/ogrencilerim')

    expect(within((await screen.findByText('Mehmet Yılmaz')).closest('tr')!).getByText('Dikkat')).toBeInTheDocument()
    expect(within(screen.getByText('Elif Işık').closest('tr')!).getByText('Normal')).toBeInTheDocument()

    await userEvent.selectOptions(screen.getByLabelText('Takip'), 'dikkat')
    await waitFor(() => expect(calls.filter((c) => c.key === 'GET /api/students').at(-1)!.query.get('status')).toBe('attention'))
  })
})

describe('Bölüm ayarları', () => {
  const defaults: DepartmentSettings = { gpaThreshold: 2, graduationEcts: 240, isDefault: true, updatedAt: null }

  it('validates, saves and shows the re-evaluation result', async () => {
    let putBody: unknown
    mockFetch({
      ...adminSession,
      'GET /api/settings/department': () => ({ status: 200, body: defaults }),
      'PUT /api/settings/department': ({ body }) => {
        putBody = body
        return {
          status: 200,
          body: {
            settings: { gpaThreshold: 2.5, graduationEcts: 236, isDefault: false, updatedAt: '2026-11-20T09:00:00Z' },
            evaluation: { created: 4, reopened: 1, resolved: 2 },
          },
        }
      },
    })
    renderApp('/ayarlar')

    expect(await screen.findByText('Bölümünüz için henüz ayar kaydedilmedi; varsayılan değerler geçerli.')).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Bölüm ayarları' })).toBeInTheDocument()
    const gpa = screen.getByLabelText('GANO eşiği')
    const ects = screen.getByLabelText("Mezuniyet AKTS'si")
    expect(gpa).toHaveValue('2.00')
    expect(ects).toHaveValue('240')
    // Ders ve müfredat ayarları kapsam dışı (5.9)
    expect(screen.queryByText(/Devamsızlık|Ders tekrarı|Müfredat/)).not.toBeInTheDocument()

    await userEvent.clear(ects)
    await userEvent.type(ects, '0')
    await userEvent.click(screen.getByRole('button', { name: 'Kaydet' }))
    expect(screen.getByText('1 ile 400 arasında tam sayı girin.')).toBeInTheDocument()
    expect(putBody).toBeUndefined()

    await userEvent.clear(ects)
    await userEvent.type(ects, '236')
    await userEvent.clear(gpa)
    // Virgüllü yazım da geçerli
    await userEvent.type(gpa, '2,5')
    await userEvent.click(screen.getByRole('button', { name: 'Kaydet' }))

    expect(await screen.findByText('Ayarlar kaydedildi. Uyarılar yeniden değerlendirildi: 5 yeni, 2 kapandı.')).toBeInTheDocument()
    expect(putBody).toEqual({ gpaThreshold: 2.5, graduationEcts: 236 })
  })

  it('is not available to advisors', async () => {
    mockFetch(advisorSession)

    renderApp('/ayarlar')

    expect(await screen.findByText('Erişim yok')).toBeInTheDocument()
  })
})
