import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import type { Appointment, StudentDetail, StudentListItem, StudentPage } from '../../api/types'
import { mockFetch, renderApp, session, user, emptyDocumentsHandler, emptyAppointmentsHandler } from '../../test/utils'

const advisorSession = { 'POST /api/auth/refresh': () => ({ status: 200, body: session() }) }
const noNotes = {
  'GET /api/students/1/curriculum-progress': () => ({ status: 200, body: { hasCurriculum: false, curriculumName: null, graduationEcts: 240, totalEcts: 0, mandatoryCount: 0, mandatoryPassed: 0, currentSemester: 5, missing: [] } }),
  ...emptyDocumentsHandler,
  ...emptyAppointmentsHandler,
  'GET /api/students/1/alerts': () => ({ status: 200, body: { items: [], followUp: null, gpaThreshold: 2 } }),
  'GET /api/students/1/meeting-notes': () => ({ status: 200, body: { items: [], totalCount: 0, page: 1, pageSize: 10, canCreate: true } }),
}

function item(overrides: Partial<StudentListItem> = {}): StudentListItem {
  return {
    id: 1,
    studentNumber: '220201034',
    firstName: 'Mehmet',
    lastName: 'Yılmaz',
    classYear: 3,
    status: 'Active',
    isActive: true,
    gpa: 1.84,
    totalEcts: 128,
    advisorName: 'Dr. Öğr. Üyesi Ayşe Kaya',
    lastMeetingDate: null,
    requiresAttention: true,
    gpaAtRisk: true,
    graduationEcts: 240,
    ...overrides,
  }
}

function page(items: StudentListItem[], totalCount = items.length, pageNumber = 1): StudentPage {
  return { items, totalCount, page: pageNumber, pageSize: 20 }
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
  currentTermEcts: 11,
  currentTermLabel: '2026 Güz',
  termResults: [
    { academicYear: '2024-2025', season: 'Fall', label: '2024 Güz', termGpa: 2.62, ectsEarned: 30 },
    { academicYear: '2024-2025', season: 'Spring', label: '2025 Bahar', termGpa: 1.71, ectsEarned: 24 },
  ],
  currentCourses: [
    { code: 'BM305', name: 'Veritabanı Yönetim Sistemleri', ects: 6, attemptNumber: 2, isRepeat: true, absenceCount: 1, absenceLimit: 4, letterGrade: null, absenceNearLimit: false },
    { code: 'BM309', name: 'Bilgisayar Ağları', ects: 5, attemptNumber: 1, isRepeat: false, absenceCount: 3, absenceLimit: 4, letterGrade: null, absenceNearLimit: true },
  ],
  advisor: { id: 1, title: 'Dr. Öğr. Üyesi', firstName: 'Ayşe', lastName: 'Kaya', email: 'ayse.kaya@ornek.edu.tr' },
  obisLastSyncedAt: '2026-11-17T00:00:00Z',
}

describe('Öğrencilerim listesi', () => {
  it('shows rows, paging summary and highlights GPA below threshold with text', async () => {
    mockFetch({
      ...advisorSession,
      'GET /api/students': () => ({ status: 200, body: page([item(), item({ id: 2, firstName: 'Elif', lastName: 'Işık', gpa: 3.1, gpaAtRisk: false, requiresAttention: false })], 31) }),
    })

    renderApp('/ogrencilerim')

    expect(await screen.findByText('Danışmanlığınızdaki 31 öğrenci')).toBeInTheDocument()
    expect(screen.getByText('31 öğrenciden 1–20 gösteriliyor')).toBeInTheDocument()
    const riskyCell = screen.getByText('1.84').closest('td')!
    expect(riskyCell).toHaveTextContent('(risk eşiğinin altında)')                 // renk tek başına anlam taşımaz
    expect(screen.getByText('3.10').closest('td')).not.toHaveTextContent('altı')
    expect(screen.getByRole('link', { name: 'Detay: Mehmet Yılmaz' })).toHaveAttribute('href', '/ogrencilerim/1')
  })

  it('searches after typing pauses and sends filters to the API', async () => {
    const calls = mockFetch({ ...advisorSession, 'GET /api/students': () => ({ status: 200, body: page([item()]) }) })
    renderApp('/ogrencilerim')
    await screen.findByText('Danışmanlığınızdaki 1 öğrenci')

    await userEvent.type(screen.getByLabelText('Ara'), 'ışık')
    await userEvent.selectOptions(screen.getByLabelText('Sınıf'), '3')
    await userEvent.selectOptions(screen.getByLabelText('GANO aralığı'), 'lt2')

    await waitFor(() => {
      const last = calls.filter((c) => c.key === 'GET /api/students').at(-1)!.query
      expect(last.get('search')).toBe('ışık')
      expect(last.get('classYear')).toBe('3')
      expect(last.get('gpaMax')).toBe('1.99')
      // Yazma + bekleme (debounce) tam takım yük altındayken 1 sn'yi aşabiliyor
    }, { timeout: 3000 })
    // Her tuşta değil, yazma bitince istek atılır
    expect(calls.filter((c) => c.query.get('search') === 'ı')).toHaveLength(0)
  })

  it('requests the selected page', async () => {
    const calls = mockFetch({
      ...advisorSession,
      'GET /api/students': ({ query }) => ({ status: 200, body: page([item()], 45, Number(query.get('page'))) }),
    })
    renderApp('/ogrencilerim')

    await userEvent.click(await screen.findByRole('button', { name: 'Sayfa 2' }))

    await waitFor(() => expect(calls.at(-1)!.query.get('page')).toBe('2'))
    expect(await screen.findByText('45 öğrenciden 21–40 gösteriliyor')).toBeInTheDocument()
  })

  it('shows a message when nothing matches', async () => {
    mockFetch({ ...advisorSession, 'GET /api/students': () => ({ status: 200, body: page([]) }) })

    renderApp('/ogrencilerim?sinif=4')

    expect(await screen.findByText('Aramanızla eşleşen öğrenci yok.')).toBeInTheDocument()
  })
})

describe('Bölüm yetkilisi listesi', () => {
  it('shows basic list without academic data', async () => {
    mockFetch({
      'POST /api/auth/refresh': () => ({
        status: 200,
        body: session(user({ roles: ['DepartmentAdmin'], displayName: 'Bölüm Yetkilisi', advisorId: null, departmentId: 1 })),
      }),
      'GET /api/students': () => ({
        status: 200,
        body: page([item({ gpa: null, totalEcts: null }), item({ id: 2, gpa: null, totalEcts: null, advisorName: null, status: 'Graduated' })]),
      }),
    })

    renderApp('/ogrenciler')

    const table = await screen.findByRole('table')
    expect(within(table).queryByText('GANO')).not.toBeInTheDocument()
    expect(within(table).getByText('Danışman')).toBeInTheDocument()
    expect(within(table).getByText('Atanmamış')).toBeInTheDocument()
    expect(within(table).getByText('Mezun')).toBeInTheDocument()
    expect(screen.queryByLabelText('GANO aralığı')).not.toBeInTheDocument()
    expect(screen.queryByRole('link', { name: /Detay/ })).not.toBeInTheDocument()
  })
})

describe('Öğrenci detay', () => {
  it('shows OBS information like the design', async () => {
    mockFetch({ ...advisorSession, 'GET /api/students/1': () => ({ status: 200, body: detail }), ...noNotes })

    renderApp('/ogrencilerim/1')

    expect(await screen.findByRole('heading', { name: 'Mehmet Yılmaz' })).toBeInTheDocument()
    expect(screen.getByText(/OBS · salt okunur · son güncelleme/)).toBeInTheDocument()
    expect(screen.getByText('GANO').parentElement).toHaveTextContent('1.84 (2.00 altı)')
    expect(screen.getByText('128')).toHaveTextContent('128 / 240')
    expect(screen.getByText('Kayıt: Eylül 2022', { exact: false })).toBeInTheDocument()

    const courses = screen.getByRole('table')
    expect(within(courses).getByText('Tekrar')).toBeInTheDocument()
    expect(within(courses).getByText('3 / 4').closest('td')).toHaveTextContent('(sınıra yakın)')
    expect(within(courses).getByText('1 / 4').closest('td')).not.toHaveTextContent('sınıra yakın')

    expect(screen.getByText('2025 Bahar').closest('li')).toHaveTextContent('1.71 (2.00 altı)')
  })

  it('opens and closes the transcript', async () => {
    mockFetch({
      ...advisorSession,
      'GET /api/students/1': () => ({ status: 200, body: detail }),
      ...noNotes,
      'GET /api/students/1/transcript': () => ({
        status: 200,
        body: {
          studentId: 1, studentNumber: '220201034', fullName: 'Mehmet Yılmaz', gpa: 1.84,
          terms: [{ academicYear: '2024-2025', season: 'Fall', label: '2024 Güz', termGpa: 2.62,
            courses: [{ code: 'BM305', name: 'Veritabanı Yönetim Sistemleri', credit: 4, ects: 6, letterGrade: 'FF', status: 'Failed', attemptNumber: 1 }] }],
        },
      }),
    })
    renderApp('/ogrencilerim/1')

    await userEvent.click(await screen.findByRole('button', { name: 'Tam transkripti görüntüle' }))

    const dialog = await screen.findByRole('dialog', { name: 'Transkript · Mehmet Yılmaz' })
    expect(await within(dialog).findByText('FF')).toBeInTheDocument()
    expect(within(dialog).getByText('FF').closest('td')).toHaveTextContent('(kaldı)')
    await userEvent.keyboard('{Escape}')
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('shows the student appointments with status badges, paging and a note link for completed ones', async () => {
    const appointment = (overrides: Partial<Appointment>): Appointment => ({
      id: 1, studentId: 1, studentNumber: '220201034', studentFirstName: 'Mehmet', studentLastName: 'Yılmaz',
      advisorName: 'Dr. Öğr. Üyesi Ayşe Kaya', date: '2026-11-25', startTime: '10:00:00', endTime: '10:20:00',
      requestedDate: '2026-11-25', requestedStartTime: '10:00:00', timeChanged: false, meetingType: 'InPerson',
      topic: 'CourseSelection', description: null, responseNote: null, status: 'Approved', effectiveStatus: 'Approved',
      cancelledByRole: null, createdAt: '2026-11-18T09:00:00Z', respondedAt: null, canApprove: false, canReject: false,
      canPropose: false, canAccept: false, canCancel: false, canMarkOutcome: false, ...overrides,
    })
    const calls = mockFetch({
      ...advisorSession,
      'GET /api/students/1': () => ({ status: 200, body: detail }),
      ...noNotes,
      'GET /api/appointments': ({ query }) => ({
        status: 200,
        body:
          query.get('page') === '2'
            ? { items: [appointment({ id: 3, date: '2026-09-22', status: 'Cancelled', effectiveStatus: 'Cancelled' })], totalCount: 6, page: 2, pageSize: 5 }
            : {
                items: [
                  appointment({ id: 1 }),
                  appointment({ id: 2, date: '2026-11-19', meetingType: 'Online', topic: 'Internship', status: 'Completed', effectiveStatus: 'Completed' }),
                ],
                totalCount: 6,
                page: 1,
                pageSize: 5,
              },
      }),
    })

    renderApp('/ogrencilerim/1')

    const card = (await screen.findByRole('heading', { name: 'Randevular' })).closest('section')!
    const rows = await within(card).findAllByRole('row')
    expect(rows[1]).toHaveTextContent('25 Kas 2026, 10:00Ders seçimiYüz yüzeOnaylandı')
    expect(rows[2]).toHaveTextContent('TamamlandıGörüşme notu yaz')
    expect(within(rows[2]!).getByRole('link', { name: 'Görüşme notu yaz' })).toHaveAttribute(
      'href',
      '/ogrencilerim/1?not=yeni&tarih=2026-11-19&tur=Online&konu=Internship',
    )
    expect(within(rows[1]!).queryByRole('link', { name: 'Görüşme notu yaz' })).not.toBeInTheDocument()
    expect(card).toHaveTextContent('6 randevudan 1–5 gösteriliyor')
    // Yalnızca bu öğrencinin randevuları istenir (yetki yine sunucuda)
    const request = calls.find((c) => c.key === 'GET /api/appointments')!
    expect(request.query.get('studentId')).toBe('1')
    expect(request.query.get('view')).toBe('All')

    await userEvent.click(within(card).getByRole('button', { name: 'Sonraki' }))

    expect(await within(card).findByText('İptal edildi')).toBeInTheDocument()
  })

  it('shows server message when access is denied', async () => {
    mockFetch({
      ...advisorSession,
      'GET /api/students/7': () => ({ status: 403, body: { title: 'Bu öğrencinin bilgilerini görme yetkiniz yok.' } }),
    })

    renderApp('/ogrencilerim/7')

    expect(await screen.findByRole('alert')).toHaveTextContent('Bu öğrencinin bilgilerini görme yetkiniz yok.')
  })
})

describe('erişim ve üst bar', () => {
  it('does not show advisor pages to students', async () => {
    mockFetch({
      'POST /api/auth/refresh': () => ({
        status: 200,
        body: session(user({ roles: ['Student'], displayName: 'Mehmet Yılmaz', studentId: 1, advisorId: null })),
      }),
    })

    renderApp('/ogrencilerim')

    expect(await screen.findByRole('heading', { name: 'Erişim yok' })).toBeInTheDocument()
  })

  it('shows the current term in the top bar', async () => {
    mockFetch({
      ...advisorSession,
      'GET /api/students': () => ({ status: 200, body: page([]) }),
      'GET /api/terms/current': () => ({
        status: 200,
        body: { academicYear: '2026-2027', season: 'Fall', label: '2026–2027 Güz', startDate: '2026-09-15', endDate: '2027-01-20', isInSession: true },
      }),
    })

    renderApp('/ogrencilerim')

    expect(await screen.findByText('2026–2027 Güz')).toBeInTheDocument()
  })
})
