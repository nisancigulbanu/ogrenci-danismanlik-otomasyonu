import { fireEvent, screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { SharedNote, StudentDashboard } from '../../api/types'
import { navigationByRole } from '../../layout/navigation'
import { homeSummary } from '../../lib/studentHome'
import { emptyStudentDashboard, mockFetch, renderApp, session, user } from '../../test/utils'

const studentSession = {
  'POST /api/auth/refresh': () => ({
    status: 200,
    body: session(user({ userName: '220201034', displayName: 'Mehmet Yılmaz', roles: ['Student'], studentId: 1, advisorId: null })),
  }),
}

function note(overrides: Partial<SharedNote> = {}): SharedNote {
  return {
    id: 1,
    meetingDate: '2026-11-14',
    meetingType: 'InPerson',
    topic: 'AcademicStatus',
    summary: 'Dönem ortalaması ve çalışma düzeni konuşuldu.',
    decision: 'Haftalık çalışma planı hazırlanacak.',
    nextStep: null,
    advisorName: 'Dr. Öğr. Üyesi Ayşe Kaya',
    ...overrides,
  }
}

const dashboard: StudentDashboard = {
  ...emptyStudentDashboard,
  advisor: {
    title: 'Dr. Öğr. Üyesi',
    firstName: 'Ayşe',
    lastName: 'Kaya',
    email: 'ayse.kaya@ornek.edu.tr',
    departmentName: 'Bilgisayar Mühendisliği',
    facultyName: 'Mühendislik Fakültesi',
  },
  academic: {
    classYear: 3,
    gpa: 1.84,
    lastTermGpa: 1.62,
    totalEcts: 128,
    graduationEcts: 240,
    currentTermLabel: '2026–2027 Güz',
    currentTermEcts: 11,
    obisLastSyncedAt: '2026-11-17T00:00:00Z',
  },
  nextAppointment: { id: 5, date: '2026-11-25', startTime: '10:00:00', meetingType: 'InPerson', topic: 'CourseSelection', topicTitle: null },
  upcomingCount: 2,
  proposals: [{ id: 7, date: '2026-11-27', startTime: '14:20:00', meetingType: 'Online', topic: 'Other', topicTitle: 'Çift anadal' }],
  proposedCount: 1,
  pendingRequestCount: 1,
  documentCorrectionCount: 1,
  documentPendingCount: 2,
  sharedNotes: [note(), note({ id: 2, meetingDate: '2026-10-02', topic: 'Internship', decision: null, nextStep: 'Staj yerini bildirecek.' })],
  sharedNoteCount: 4,
}

function renderHome(body: StudentDashboard = dashboard, extra: Parameters<typeof mockFetch>[0] = {}) {
  const calls = mockFetch({
    ...studentSession,
    'GET /api/student/dashboard': () => ({ status: 200, body }),
    ...extra,
  })
  renderApp('/ana-sayfa')
  return calls
}

describe('Öğrenci ana sayfası', () => {
  it('greets the student and summarises what needs attention', async () => {
    renderHome()

    expect(await screen.findByRole('heading', { name: 'Hoş geldiniz, Mehmet' })).toBeInTheDocument()
    expect(
      screen.getByText(
        '21 Kasım 2026, Cumartesi · Yanıt bekleyen 1 saat öneriniz var · 1 belgeniz için düzeltme istendi · Sıradaki randevunuz Çarşamba 25 Kasım, 10:00',
      ),
    ).toBeInTheDocument()
  })

  it('shows the advisor card with OBS label and a link to request an appointment', async () => {
    renderHome()

    const card = await screen.findByRole('region', { name: 'Danışmanınız' })
    expect(card).toHaveTextContent('Dr. Öğr. Üyesi Ayşe Kaya')
    expect(card).toHaveTextContent('Mühendislik Fakültesi, Bilgisayar Mühendisliği · ayse.kaya@ornek.edu.tr')
    expect(card).toHaveTextContent('OBS')
    expect(within(card).getByRole('link', { name: 'Randevu talep et' })).toHaveAttribute('href', '/randevularim')
  })

  it('explains when there is no advisor yet', async () => {
    renderHome({ ...emptyStudentDashboard })

    expect(await screen.findByText(/Henüz atanmış bir danışmanınız yok/)).toBeInTheDocument()
    expect(screen.queryByRole('region', { name: 'Danışmanınız' })).not.toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Randevu talep et' })).not.toBeInTheDocument()
  })

  it('shows the academic summary as OBS totals with neutral GPA and no course list', async () => {
    renderHome()

    const panel = await screen.findByRole('region', { name: 'Akademik özet (OBS, salt okunur)' })
    expect(within(panel).getByText('1.84')).toBeInTheDocument()
    expect(within(panel).getByText('1.62')).toBeInTheDocument()
    expect(panel).toHaveTextContent('128 / 240')
    expect(panel).toHaveTextContent('Bu dönem (2026–2027 Güz)11 AKTS')
    // GANO eşik altında olsa da risk vurgusu yok (eşik öğrenciye dönmez, K-34)
    expect(panel).not.toHaveTextContent(/altı|risk/i)
    expect(panel.querySelector('[class*="warning"] [class*="value"], [class*="tile"][class*="warning"]')).toBeNull()

    // Ders listesi, notlar ve devamsızlık kapsam dışıdır (5.9)
    expect(within(panel).queryByRole('table')).not.toBeInTheDocument()
    expect(panel).not.toHaveTextContent(/Devamsızlık|zorunlu ders/i)
  })

  it('shows the next appointment and lets the student accept a proposed time', async () => {
    let accepted = false
    const calls = renderHome(dashboard, {
      'POST /api/appointments/7/accept': () => {
        accepted = true
        return { status: 200, body: {} }
      },
    })

    const card = (await screen.findByRole('heading', { name: 'Randevularım' })).closest('section')!
    expect(card).toHaveTextContent('Çarşamba 25 Kasım, 10:00')
    expect(card).toHaveTextContent('Ders seçimi · Yüz yüze')
    expect(card).toHaveTextContent('1 randevu daha')
    expect(card).toHaveTextContent('Önerilen saat: Cuma 27 Kasım, 14:20')
    expect(card).toHaveTextContent('Diğer: Çift anadal · Online')     // 8.1: "Diğer" konusunun başlığı
    expect(card).toHaveTextContent('Danışmanınızın yanıtını bekleyen 1 talebiniz var.')

    fireEvent.click(within(card).getByRole('button', { name: 'Kabul et' }))

    await screen.findByRole('heading', { name: 'Hoş geldiniz, Mehmet' })
    await expect.poll(() => accepted).toBe(true)
    // Ana sayfa yeniden sorulur (kart güncellensin)
    await expect.poll(() => calls.filter((c) => c.key === 'GET /api/student/dashboard').length).toBeGreaterThan(1)
  })

  it('shows document status counts with a link to the documents page', async () => {
    renderHome()

    const card = (await screen.findByRole('heading', { name: 'Belgelerim' })).closest('section')!
    expect(card).toHaveTextContent('Düzeltme istendi 1 belge için düzeltilmiş sürüm göndermeniz bekleniyor.')
    expect(card).toHaveTextContent('İnceleniyor 2 belgeniz danışmanınızın incelemesini bekliyor.')
    expect(within(card).getByRole('link', { name: 'Belgelerime git' })).toHaveAttribute('href', '/belgelerim')
  })

  it('shows empty states when nothing is waiting', async () => {
    renderHome({ ...emptyStudentDashboard })

    expect(await screen.findByText('Onaylanmış yaklaşan randevunuz yok.')).toBeInTheDocument()
    expect(screen.getByText('İşlem bekleyen belgeniz yok.')).toBeInTheDocument()
    expect(screen.getByText('Danışmanınızın sizinle paylaştığı bir görüşme notu yok.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Tüm notlar/ })).not.toBeInTheDocument()
    expect(screen.getByText(/Bekleyen bir işiniz yok/)).toBeInTheDocument()
  })

  it('shows latest shared notes and opens all of them from the student-only endpoint', async () => {
    const calls = renderHome(dashboard, {
      'GET /api/student/meeting-notes': ({ query }) => ({
        status: 200,
        body: {
          items: query.get('page') === '2' ? [note({ id: 9, summary: 'En eski not.' })] : [note({ id: 3, summary: 'Birinci sayfa notu.' })],
          totalCount: 11,
          page: Number(query.get('page')),
          pageSize: 10,
        },
      }),
    })

    const card = (await screen.findByRole('heading', { name: 'Görüşme notları' })).closest('section')!
    expect(card).toHaveTextContent('Dönem ortalaması ve çalışma düzeni konuşuldu.')
    expect(card).toHaveTextContent('Alınan karar: Haftalık çalışma planı hazırlanacak.')
    expect(card).toHaveTextContent('Sonraki adım: Staj yerini bildirecek.')

    fireEvent.click(within(card).getByRole('button', { name: 'Tüm notlar (4)' }))

    const dialog = await screen.findByRole('dialog', { name: 'Görüşme notları' })
    expect(await within(dialog).findByText('Birinci sayfa notu.')).toBeInTheDocument()
    fireEvent.click(within(dialog).getByRole('button', { name: /Sonraki/ }))
    expect(await within(dialog).findByText('En eski not.')).toBeInTheDocument()
    // Danışmanın tam not listesi (takip/uyarı alanlarıyla) hiç çağrılmaz
    expect(calls.some((c) => c.key.startsWith('GET /api/students/'))).toBe(false)
  })

  it('is no longer a placeholder in the student menu', () => {
    const home = navigationByRole.Student.find((item) => item.path === '/ana-sayfa')!
    expect(home.plannedStep).toBeUndefined()
  })
})

describe('studentHome yardımcıları', () => {
  it('builds the summary sentence from what the student needs to do', () => {
    const none = { proposedCount: 0, documentCorrectionCount: 0, nextAppointment: null }
    expect(homeSummary(none)).toBe('Bekleyen bir işiniz yok')
    expect(homeSummary({ ...none, documentCorrectionCount: 2 })).toBe('2 belgeniz için düzeltme istendi')
    expect(homeSummary({ ...none, nextAppointment: dashboard.nextAppointment })).toBe('Sıradaki randevunuz Çarşamba 25 Kasım, 10:00')
  })


})
