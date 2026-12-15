import { fireEvent, screen, within } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import type {
  Appointment,
  AppointmentSlots,
  AvailabilityResponse,
  AvailabilityTermOption,
  AvailabilityWindow,
} from '../../api/types'
import {
  addDaysIso,
  appointmentBadge,
  appointmentDateRange,
  formatSlotLong,
  newNotePath,
  newNoteValuesFrom,
  responseNoteLabel,
  weekRangeLabel,
  mondayOf,
} from '../../lib/appointments'
import { todayIsoDate } from '../../lib/format'
import { mockFetch, renderApp, session, user } from '../../test/utils'

const studentSession = {
  'POST /api/auth/refresh': () => ({
    status: 200,
    body: session(user({ userName: '220201034', displayName: 'Mehmet Yılmaz', roles: ['Student'], studentId: 1, advisorId: null })),
  }),
}
const advisorSession = { 'POST /api/auth/refresh': () => ({ status: 200, body: session() }) }

/** Dönem seçici (8.5): sonraki, güncel ve programı olan geçmiş dönem; yeniden eskiye. */
const availabilityTerms: AvailabilityTermOption[] = [
  { academicYear: '2026-2027', season: 'Spring', label: '2026–2027 Bahar', isCurrent: false, isEditable: true, hasWindows: false },
  { academicYear: '2026-2027', season: 'Fall', label: '2026–2027 Güz', isCurrent: true, isEditable: true, hasWindows: true },
  { academicYear: '2025-2026', season: 'Spring', label: '2025–2026 Bahar', isCurrent: false, isEditable: false, hasWindows: true },
]

function availability(windows: AvailabilityWindow[], term: Partial<AvailabilityResponse> = {}): AvailabilityResponse {
  return {
    slotMinutes: 20,
    bookingHorizonDays: 28,
    academicYear: '2026-2027',
    season: 'Fall',
    termLabel: '2026–2027 Güz',
    isEditable: true,
    windows,
    terms: availabilityTerms,
    ...term,
  }
}

const slots: AppointmentSlots = {
  weekStart: '2026-10-26',
  firstWeekStart: '2026-10-26',
  lastWeekStart: '2026-11-23',
  slotMinutes: 20,
  advisor: {
    title: 'Dr. Öğr. Üyesi',
    firstName: 'Ayşe',
    lastName: 'Kaya',
    email: 'ayse.kaya@ornek.edu.tr',
    departmentName: 'Bilgisayar Mühendisliği',
    facultyName: 'Mühendislik Fakültesi',
  },
  slots: [
    { date: '2026-10-26', startTime: '10:00:00', endTime: '10:20:00', state: 'Past' },
    { date: '2026-10-28', startTime: '11:00:00', endTime: '11:20:00', state: 'Taken' },
    { date: '2026-10-28', startTime: '14:00:00', endTime: '14:20:00', state: 'Available' },
  ],
  openRequestCount: 0,
  maxOpenRequests: 2,
  canRequest: true,
}

function appointment(overrides: Partial<Appointment>): Appointment {
  return {
    id: 1,
    studentId: 1,
    studentNumber: '220201034',
    studentFirstName: 'Mehmet',
    studentLastName: 'Yılmaz',
    advisorName: 'Dr. Öğr. Üyesi Ayşe Kaya',
    date: '2026-10-28',
    startTime: '11:00:00',
    endTime: '11:20:00',
    requestedDate: '2026-10-28',
    requestedStartTime: '11:00:00',
    timeChanged: false,
    meetingType: 'InPerson',
    topic: 'AcademicStatus',
    topicTitle: null,
    description: null,
    responseNote: null,
    status: 'Approved',
    effectiveStatus: 'Approved',
    cancelledByRole: null,
    createdAt: '2026-10-20T09:00:00Z',
    respondedAt: null,
    canApprove: false,
    canReject: false,
    canPropose: false,
    canAccept: false,
    canCancel: false,
    canMarkOutcome: false,
    ...overrides,
  }
}

const page = (items: Appointment[]) => ({ status: 200, body: { items, totalCount: items.length, page: 1, pageSize: 10 } })

describe('öğrencinin randevu ekranı', () => {
  it('shows advisor card, week grid and requests table', async () => {
    mockFetch({
      ...studentSession,
      'GET /api/appointment-slots': () => ({ status: 200, body: slots }),
      'GET /api/appointments': () =>
        page([
          appointment({ id: 1 }),
          appointment({
            id: 2,
            date: '2026-09-23',
            requestedDate: '2026-09-22',
            requestedStartTime: '15:00:00',
            startTime: '10:00:00',
            timeChanged: true,
            status: 'Proposed',
            effectiveStatus: 'Proposed',
            meetingType: 'Online',
            topic: 'CourseSelection',
            responseNote: 'O saatte dersim var.',
            canAccept: true,
            canCancel: true,
          }),
          appointment({
            id: 4,
            status: 'Cancelled',
            effectiveStatus: 'Cancelled',
            cancelledByRole: 'Student',
            responseNote: 'Sınavım aynı saate denk geldi.',
          }),
        ]),
    })

    renderApp('/randevularim')

    expect(await screen.findByRole('heading', { name: 'Randevu talebi oluştur' })).toBeInTheDocument()
    const advisor = await screen.findByRole('region', { name: 'Danışmanınız' })
    expect(advisor).toHaveTextContent('Dr. Öğr. Üyesi Ayşe Kaya')
    expect(advisor).toHaveTextContent('ayse.kaya@ornek.edu.tr')
    expect(advisor).toHaveTextContent('OBS')

    expect(screen.getByText('26 – 30 Ekim 2026')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Önceki hafta' })).toBeDisabled()
    expect(screen.getByRole('button', { name: /^10:00\s*\(geçti\)$/ })).toBeDisabled()
    expect(screen.getByRole('button', { name: /^11:00\s*\(dolu\)$/ })).toBeDisabled()
    // Saati geçmiş boş dilim yalnızca soluk; randevu alınmış dilim üstü çizili
    expect(screen.getByRole('button', { name: /^10:00\s*\(geçti\)$/ })).toHaveClass('past')
    expect(screen.getByRole('button', { name: /^10:00\s*\(geçti\)$/ })).not.toHaveClass('taken')
    expect(screen.getByRole('button', { name: /^11:00\s*\(dolu\)$/ })).toHaveClass('taken')
    expect(screen.getByRole('button', { name: '14:00' })).toBeEnabled()
    expect(screen.getByText('Görüşmeler 20 dakikadır')).toBeInTheDocument()

    const table = (await screen.findByRole('heading', { name: 'Taleplerim' })).closest('section')!
    const rows = within(table).getAllByRole('row')
    expect(rows[1]).toHaveTextContent('28 Eki 2026, 11:00')
    expect(rows[1]).toHaveTextContent('Onaylandı')
    expect(rows[2]).toHaveTextContent('Saat değişti → 23 Eyl')
    expect(rows[2]).toHaveTextContent('İstediğiniz: 22 Eyl 15:00 · Önerilen: 10:00')
    expect(rows[2]).toHaveTextContent('Danışman notu: O saatte dersim var.')
    // Öğrencinin kendi iptal açıklaması danışmanın notu gibi gösterilmez
    expect(rows[3]).toHaveTextContent('Açıklamanız: Sınavım aynı saate denk geldi.')
    expect(rows[3]).not.toHaveTextContent('Danışman notu')
    expect(within(rows[1]!).queryByRole('button')).not.toBeInTheDocument()
    expect(within(rows[2]!).getByRole('button', { name: 'Kabul et' })).toBeInTheDocument()
  })

  it('sends a request with the selected slot', async () => {
    let body: unknown
    mockFetch({
      ...studentSession,
      'GET /api/appointment-slots': () => ({ status: 200, body: slots }),
      'GET /api/appointments': () => page([]),
      'POST /api/appointments': (request) => {
        body = request.body
        return { status: 201, body: appointment({ status: 'Pending', effectiveStatus: 'Pending' }) }
      },
    })

    renderApp('/randevularim')

    fireEvent.click(await screen.findByRole('button', { name: 'Talebi gönder' }))
    expect(await screen.findByText('Önce bir saat seçin.')).toBeInTheDocument()

    fireEvent.click(screen.getByRole('button', { name: '14:00' }))
    expect(screen.getByRole('button', { name: '14:00' })).toHaveAttribute('aria-pressed', 'true')
    expect(screen.getByText('Çarşamba 28 Ekim, 14:00–14:20')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('radio', { name: 'Online' }))
    fireEvent.change(screen.getByLabelText('Konu'), { target: { value: 'Internship' } })
    fireEvent.change(screen.getByLabelText(/Açıklama/), { target: { value: '  Staj yeri  ' } })
    fireEvent.click(screen.getByRole('button', { name: 'Talebi gönder' }))

    expect(await screen.findByText(/Talebiniz danışmanınıza iletildi/)).toBeInTheDocument()
    expect(body).toEqual({
      date: '2026-10-28',
      startTime: '14:00:00',
      meetingType: 'Online',
      topic: 'Internship',
      topicTitle: null,
      description: 'Staj yeri',
    })
  })

  it('asks for a required title when the topic is "Diğer"', async () => {
    let body: unknown
    mockFetch({
      ...studentSession,
      'GET /api/appointment-slots': () => ({ status: 200, body: slots }),
      'GET /api/appointments': () => page([]),
      'POST /api/appointments': (request) => {
        body = request.body
        return { status: 201, body: appointment({ status: 'Pending', effectiveStatus: 'Pending' }) }
      },
    })

    renderApp('/randevularim')

    fireEvent.click(await screen.findByRole('button', { name: '14:00' }))
    expect(screen.queryByLabelText('Konu başlığı')).not.toBeInTheDocument()
    fireEvent.change(screen.getByLabelText('Konu'), { target: { value: 'Other' } })
    const title = screen.getByLabelText('Konu başlığı')
    expect(title).toBeRequired()

    // Başlıksız gönderilmez
    fireEvent.click(screen.getByRole('button', { name: 'Talebi gönder' }))
    expect(await screen.findByText('Konu başlığını yazın.')).toBeInTheDocument()
    expect(title).toHaveAttribute('aria-invalid', 'true')
    expect(body).toBeUndefined()

    fireEvent.change(title, { target: { value: '  Çift anadal başvurusu  ' } })
    expect(screen.queryByText('Konu başlığını yazın.')).not.toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Talebi gönder' }))

    expect(await screen.findByText(/Talebiniz danışmanınıza iletildi/)).toBeInTheDocument()
    expect(body).toMatchObject({ topic: 'Other', topicTitle: 'Çift anadal başvurusu' })

    // Başka konuya dönülünce alan kapanır
    fireEvent.change(screen.getByLabelText('Konu'), { target: { value: 'Career' } })
    expect(screen.queryByLabelText('Konu başlığı')).not.toBeInTheDocument()
  })

  it('shows server conflict message', async () => {
    mockFetch({
      ...studentSession,
      'GET /api/appointment-slots': () => ({ status: 200, body: slots }),
      'GET /api/appointments': () => page([]),
      'POST /api/appointments': () => ({ status: 409, body: { title: 'Bu saat dolu. Lütfen başka bir saat seçin.' } }),
    })

    renderApp('/randevularim')

    fireEvent.click(await screen.findByRole('button', { name: '14:00' }))
    fireEvent.click(screen.getByRole('button', { name: 'Talebi gönder' }))

    expect(await screen.findByText('Bu saat dolu. Lütfen başka bir saat seçin.')).toBeInTheDocument()
  })

  it('disables the form when the open request limit is reached', async () => {
    mockFetch({
      ...studentSession,
      'GET /api/appointment-slots': () => ({ status: 200, body: { ...slots, openRequestCount: 2, canRequest: false } }),
      'GET /api/appointments': () => page([]),
    })

    renderApp('/randevularim')

    expect(await screen.findByText(/en fazla 2 açık talebiniz olabilir/)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Talebi gönder' })).toBeDisabled()
  })

  it('loads the next week', async () => {
    const calls = mockFetch({
      ...studentSession,
      'GET /api/appointment-slots': ({ query }) => ({
        status: 200,
        body: query.get('weekStart') ? { ...slots, weekStart: '2026-11-02', slots: [] } : slots,
      }),
      'GET /api/appointments': () => page([]),
    })

    renderApp('/randevularim')

    fireEvent.click(await screen.findByRole('button', { name: 'Sonraki hafta' }))

    expect(await screen.findByText('2 – 6 Kasım 2026')).toBeInTheDocument()
    expect(calls.some((c) => c.key === 'GET /api/appointment-slots' && c.query.get('weekStart') === '2026-11-02')).toBe(true)
    expect(screen.getByText(/bu hafta müsait saati yok/)).toBeInTheDocument()
  })

  it('accepts a proposed time and cancels a request', async () => {
    const posted: string[] = []
    mockFetch({
      ...studentSession,
      'GET /api/appointment-slots': () => ({ status: 200, body: slots }),
      'GET /api/appointments': () =>
        page([appointment({ id: 7, status: 'Proposed', effectiveStatus: 'Proposed', timeChanged: true, canAccept: true, canCancel: true })]),
      'POST /api/appointments/7/accept': () => {
        posted.push('accept')
        return { status: 200, body: appointment({ id: 7 }) }
      },
      'POST /api/appointments/7/cancel': (request) => {
        posted.push(`cancel:${JSON.stringify(request.body)}`)
        return { status: 200, body: appointment({ id: 7, status: 'Cancelled', effectiveStatus: 'Cancelled' }) }
      },
    })

    renderApp('/randevularim')

    fireEvent.click(await screen.findByRole('button', { name: 'Kabul et' }))
    await vi.waitFor(() => expect(posted).toContain('accept'))

    fireEvent.click(screen.getByRole('button', { name: 'İptal et' }))
    const dialog = await screen.findByRole('dialog', { name: 'Talebi iptal et' })
    fireEvent.click(within(dialog).getByRole('button', { name: 'İptal et' }))
    await vi.waitFor(() => expect(posted).toContain('cancel:{"note":null}'))
  })

  it('explains when the student has no advisor', async () => {
    mockFetch({
      ...studentSession,
      'GET /api/appointment-slots': () => ({ status: 200, body: { ...slots, advisor: null, slots: [], canRequest: false } }),
      'GET /api/appointments': () => page([]),
    })

    renderApp('/randevularim')

    expect(await screen.findByText(/Henüz atanmış bir danışmanınız yok/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Talebi gönder' })).not.toBeInTheDocument()
    expect(await screen.findByText('Henüz randevu talebiniz yok.')).toBeInTheDocument()
  })
})

describe('danışmanın randevu ekranı', () => {
  const emptyLists = {
    'GET /api/appointments': ({ query }: { query: URLSearchParams }) => {
      switch (query.get('view')) {
        case 'Pending':
          return page([
            appointment({
              id: 1,
              status: 'Pending',
              effectiveStatus: 'Pending',
              description: 'Ders seçimi hakkında',
              canApprove: true,
              canReject: true,
              canPropose: true,
            }),
          ])
        case 'Outcome':
          return page([
            appointment({
              id: 2,
              studentId: 5,
              studentFirstName: 'Elif',
              studentLastName: 'Şahin',
              date: '2026-11-19',
              effectiveStatus: 'AwaitingOutcome',
              meetingType: 'Online',
              topic: 'Internship',
              canMarkOutcome: true,
            }),
          ])
        case 'Upcoming':
          return page([appointment({ id: 3, canCancel: true })])
        default:
          return page([])
      }
    },
  }

  it('lists pending, upcoming and outcome sections with server permissions', async () => {
    mockFetch({ ...advisorSession, ...emptyLists })

    renderApp('/randevular')

    const pending = (await screen.findByRole('heading', { name: 'Bekleyen talepler' })).closest('section')!
    expect(await within(pending).findByRole('link', { name: 'Mehmet Yılmaz' })).toHaveAttribute('href', '/ogrencilerim/1')
    expect(pending).toHaveTextContent('Akademik durum · Yüz yüze')
    expect(pending).toHaveTextContent('Ders seçimi hakkında')
    expect(within(pending).getByRole('button', { name: 'Onayla' })).toBeInTheDocument()
    expect(within(pending).getByRole('button', { name: 'Reddet' })).toBeInTheDocument()

    const upcoming = screen.getByRole('heading', { name: 'Yaklaşan randevular' }).closest('section')!
    expect(await within(upcoming).findByRole('button', { name: 'İptal et' })).toBeInTheDocument()

    const outcome = screen.getByRole('heading', { name: 'Sonuç bekleyenler' }).closest('section')!
    expect(await within(outcome).findByRole('button', { name: 'Tamamlandı' })).toBeInTheDocument()
    expect(within(outcome).getByRole('button', { name: 'Gelmedi' })).toBeInTheDocument()

    // Öğrenci yanıtı bekleyen öneri yoksa bölüm gösterilmez
    expect(screen.queryByRole('heading', { name: 'Öğrencinin yanıtını bekleyen öneriler' })).not.toBeInTheDocument()
    expect(await screen.findByText('Geçmiş randevu yok.')).toBeInTheDocument()
  })

  it('labels notes by who wrote them in past appointments', async () => {
    mockFetch({
      ...advisorSession,
      'GET /api/appointments': ({ query }: { query: URLSearchParams }) =>
        query.get('view') === 'Past'
          ? page([
              appointment({
                id: 6,
                status: 'Cancelled',
                effectiveStatus: 'Cancelled',
                cancelledByRole: 'Student',
                responseNote: 'Sınavım aynı saate denk geldi.',
              }),
              appointment({ id: 7, status: 'Rejected', effectiveStatus: 'Rejected', responseNote: 'O gün izinliyim.' }),
            ])
          : page([]),
    })

    renderApp('/randevular')

    const past = (await screen.findByRole('heading', { name: 'Geçmiş' })).closest('section')!
    expect(await within(past).findByText('Öğrencinin açıklaması: Sınavım aynı saate denk geldi.')).toBeInTheDocument()
    expect(within(past).getByText('Notunuz: O gün izinliyim.')).toBeInTheDocument()
  })

  it('filters past appointments by date on the server and leaves other sections unfiltered', async () => {
    const calls = mockFetch({ ...advisorSession, ...emptyLists })

    renderApp('/randevular')

    const past = (await screen.findByRole('heading', { name: 'Geçmiş' })).closest('section')!
    expect(await within(past).findByText('Geçmiş randevu yok.')).toBeInTheDocument()
    // Filtre yalnızca Geçmiş bölümünde
    const upcoming = screen.getByRole('heading', { name: 'Yaklaşan randevular' }).closest('section')!
    expect(within(upcoming).queryByLabelText('Tarih')).not.toBeInTheDocument()

    fireEvent.change(within(past).getByLabelText('Tarih'), { target: { value: 'last30' } })

    const today = todayIsoDate()
    const pastCalls = () => calls.filter((c) => c.key === 'GET /api/appointments' && c.query.get('view') === 'Past')
    await vi.waitFor(() => expect(pastCalls().at(-1)!.query.get('from')).toBe(addDaysIso(today, -30)))
    expect(pastCalls().at(-1)!.query.get('to')).toBe(today)
    expect(pastCalls().at(-1)!.query.get('page')).toBe('1')
    expect(await within(past).findByText('Bu tarih aralığında randevu yok.')).toBeInTheDocument()
    // Diğer bölümlerin istekleri tarih almaz
    expect(calls.filter((c) => c.key === 'GET /api/appointments' && c.query.get('view') !== 'Past').every((c) => !c.query.get('from'))).toBe(true)

    // Ters aralıkta uyarı gösterilir, istek atılmaz
    fireEvent.change(within(past).getByLabelText('Tarih'), { target: { value: 'custom' } })
    fireEvent.change(within(past).getByLabelText('Başlangıç'), { target: { value: '2026-11-20' } })
    fireEvent.change(within(past).getByLabelText('Bitiş'), { target: { value: '2026-11-10' } })
    expect(await within(past).findByText('Bitiş tarihi başlangıç tarihinden önce olamaz.')).toBeInTheDocument()
    expect(pastCalls().some((c) => c.query.get('to') === '2026-11-10')).toBe(false)
  })

  it('marks completed and links to a prefilled meeting note', async () => {
    mockFetch({
      ...advisorSession,
      ...emptyLists,
      'POST /api/appointments/2/complete': () => ({
        status: 200,
        body: appointment({
          id: 2,
          studentId: 5,
          studentFirstName: 'Elif',
          studentLastName: 'Şahin',
          date: '2026-11-19',
          meetingType: 'Online',
          topic: 'Internship',
          status: 'Completed',
          effectiveStatus: 'Completed',
        }),
      }),
    })

    renderApp('/randevular')

    const outcome = (await screen.findByRole('heading', { name: 'Sonuç bekleyenler' })).closest('section')!
    fireEvent.click(await within(outcome).findByRole('button', { name: 'Tamamlandı' }))

    const link = await screen.findByRole('link', { name: 'Görüşme notu yaz' })
    expect(link).toHaveAttribute('href', '/ogrencilerim/5?not=yeni&tarih=2026-11-19&tur=Online&konu=Internship')
    expect(screen.getByText(/Elif Şahin ile görüşme tamamlandı olarak işaretlendi/)).toBeInTheDocument()
  })

  it('requires a reason to cancel an approved appointment', async () => {
    let body: unknown
    mockFetch({
      ...advisorSession,
      ...emptyLists,
      'POST /api/appointments/3/cancel': (request) => {
        body = request.body
        return { status: 200, body: appointment({ id: 3, status: 'Cancelled', effectiveStatus: 'Cancelled' }) }
      },
    })

    renderApp('/randevular')

    const upcoming = (await screen.findByRole('heading', { name: 'Yaklaşan randevular' })).closest('section')!
    fireEvent.click(await within(upcoming).findByRole('button', { name: 'İptal et' }))
    const dialog = await screen.findByRole('dialog', { name: 'Randevuyu iptal et' })
    fireEvent.click(within(dialog).getByRole('button', { name: 'İptal et' }))
    expect(await within(dialog).findByText('Öğrenciye bir açıklama yazın.')).toBeInTheDocument()
    expect(body).toBeUndefined()

    fireEvent.change(within(dialog).getByLabelText('Öğrenciye açıklama'), { target: { value: 'Toplantı çıktı.' } })
    fireEvent.click(within(dialog).getByRole('button', { name: 'İptal et' }))
    await vi.waitFor(() => expect(body).toEqual({ note: 'Toplantı çıktı.' }))
  })

  it('proposes another time from own slots', async () => {
    let body: unknown
    mockFetch({
      ...advisorSession,
      ...emptyLists,
      'GET /api/appointment-slots': () => ({ status: 200, body: { ...slots, advisor: null, canRequest: false } }),
      'POST /api/appointments/1/propose': (request) => {
        body = request.body
        return { status: 200, body: appointment({ id: 1, status: 'Proposed', effectiveStatus: 'Proposed' }) }
      },
    })

    renderApp('/randevular')

    const pending = (await screen.findByRole('heading', { name: 'Bekleyen talepler' })).closest('section')!
    fireEvent.click(await within(pending).findByRole('button', { name: 'Başka saat öner' }))
    const dialog = await screen.findByRole('dialog', { name: 'Başka saat öner' })
    fireEvent.click(within(dialog).getByRole('button', { name: 'Saati öner' }))
    expect(await within(dialog).findByText('Önermek için bir saat seçin.')).toBeInTheDocument()

    fireEvent.click(await within(dialog).findByRole('button', { name: '14:00' }))
    fireEvent.change(within(dialog).getByLabelText(/Öğrenciye not/), { target: { value: 'Uygun mu?' } })
    fireEvent.click(within(dialog).getByRole('button', { name: 'Saati öner' }))

    await vi.waitFor(() => expect(body).toEqual({ date: '2026-10-28', startTime: '14:00:00', note: 'Uygun mu?' }))
  })

  it('edits weekly availability', async () => {
    let saved: unknown
    mockFetch({
      ...advisorSession,
      ...emptyLists,
      'GET /api/availability/me': () => ({
        status: 200,
        body: availability([{ dayOfWeek: 'Monday', startTime: '10:00:00', endTime: '11:00:00' }]),
      }),
      'POST /api/availability/me/impact': () => ({ status: 200, body: { outsideAppointments: [] } }),
      'PUT /api/availability/me': (request) => {
        saved = request.body
        return { status: 200, body: availability((request.body as { windows: AvailabilityWindow[] }).windows) }
      },
    })

    renderApp('/randevular')

    fireEvent.click(await screen.findByRole('button', { name: 'Müsait saatlerim' }))
    const dialog = await screen.findByRole('dialog', { name: 'Müsait saatlerim' })
    expect(await within(dialog).findByLabelText('Gün 1')).toHaveValue('Monday')

    fireEvent.click(within(dialog).getByRole('button', { name: 'Aralık ekle' }))
    fireEvent.change(within(dialog).getByLabelText('Gün 2'), { target: { value: 'Wednesday' } })
    fireEvent.change(within(dialog).getAllByLabelText('Başlangıç')[1]!, { target: { value: '14:00:00' } })
    fireEvent.change(within(dialog).getAllByLabelText('Bitiş')[1]!, { target: { value: '15:00:00' } })
    fireEvent.click(within(dialog).getByRole('button', { name: 'Pazartesi 10:00–11:00 aralığını kaldır' }))
    fireEvent.click(within(dialog).getByRole('button', { name: 'Kaydet' }))

    await vi.waitFor(() =>
      expect(saved).toEqual({
        windows: [{ dayOfWeek: 'Wednesday', startTime: '14:00:00', endTime: '15:00:00' }],
        academicYear: '2026-2027',
        season: 'Fall',
      }),
    )
  })

  it('warns before saving availability that leaves appointments outside', async () => {
    let saved = false
    mockFetch({
      ...advisorSession,
      ...emptyLists,
      'GET /api/availability/me': () => ({
        status: 200,
        body: availability([{ dayOfWeek: 'Wednesday', startTime: '10:00:00', endTime: '12:00:00' }]),
      }),
      'POST /api/availability/me/impact': () => ({
        status: 200,
        body: { outsideAppointments: [appointment({ id: 7, status: 'Approved', effectiveStatus: 'Approved' })] },
      }),
      'PUT /api/availability/me': (request) => {
        saved = true
        return { status: 200, body: availability((request.body as { windows: AvailabilityWindow[] }).windows) }
      },
    })

    renderApp('/randevular')

    fireEvent.click(await screen.findByRole('button', { name: 'Müsait saatlerim' }))
    const dialog = await screen.findByRole('dialog', { name: 'Müsait saatlerim' })
    fireEvent.click(await within(dialog).findByRole('button', { name: 'Çarşamba 10:00–12:00 aralığını kaldır' }))
    fireEvent.click(within(dialog).getByRole('button', { name: 'Kaydet' }))

    expect(await within(dialog).findByText(/Bu değişiklik 2026–2027 Güz dönemindeki 1 randevuyu müsait saatlerinizin dışında bırakıyor/)).toBeInTheDocument()
    expect(within(dialog).getByRole('list', { name: 'Dışarıda kalacak randevular' })).toHaveTextContent('Mehmet Yılmaz')
    expect(saved).toBe(false)

    fireEvent.click(within(dialog).getByRole('button', { name: 'Yine de kaydet' }))
    await vi.waitFor(() => expect(saved).toBe(true))
  })

  it('switches term and saves the program of the selected term (8.5)', async () => {
    let saved: unknown
    const calls = mockFetch({
      ...advisorSession,
      ...emptyLists,
      'GET /api/availability/me': ({ query }) =>
        query.get('season') === 'Spring' && query.get('academicYear') === '2026-2027'
          ? { status: 200, body: availability([], { season: 'Spring', termLabel: '2026–2027 Bahar' }) }
          : { status: 200, body: availability([{ dayOfWeek: 'Monday', startTime: '10:00:00', endTime: '11:00:00' }]) },
      'POST /api/availability/me/impact': () => ({ status: 200, body: { outsideAppointments: [] } }),
      'PUT /api/availability/me': (request) => {
        saved = request.body
        return { status: 200, body: availability([]) }
      },
    })

    renderApp('/randevular')

    fireEvent.click(await screen.findByRole('button', { name: 'Müsait saatlerim' }))
    const dialog = await screen.findByRole('dialog', { name: 'Müsait saatlerim' })
    const termSelect = await within(dialog).findByLabelText('Dönem')
    expect(within(termSelect).getAllByRole('option').map((o) => o.textContent)).toEqual([
      '2026–2027 Bahar (sonraki dönem)',
      '2026–2027 Güz (bu dönem)',
      '2025–2026 Bahar (salt okunur)',
    ])
    expect(termSelect).toHaveValue('2026-2027|Fall')

    fireEvent.change(termSelect, { target: { value: '2026-2027|Spring' } })
    expect(await within(dialog).findByText(/Bu dönem için müsait saatiniz yok/)).toBeInTheDocument()
    expect(within(dialog).getByLabelText('Dönem')).toHaveValue('2026-2027|Spring')

    fireEvent.click(within(dialog).getByRole('button', { name: 'Aralık ekle' }))
    fireEvent.click(within(dialog).getByRole('button', { name: 'Kaydet' }))

    await vi.waitFor(() =>
      expect(saved).toEqual({
        windows: [{ dayOfWeek: 'Monday', startTime: '10:00:00', endTime: '11:00:00' }],
        academicYear: '2026-2027',
        season: 'Spring',
      }),
    )
    const impact = calls.filter((c) => c.key === 'POST /api/availability/me/impact')
    expect(impact).toHaveLength(1)
  })

  it('copies the program of another term into the form (8.5)', async () => {
    mockFetch({
      ...advisorSession,
      ...emptyLists,
      'GET /api/availability/me': ({ query }) =>
        query.get('academicYear') === '2025-2026'
          ? {
              status: 200,
              body: availability([{ dayOfWeek: 'Thursday', startTime: '13:00:00', endTime: '14:00:00' }], {
                academicYear: '2025-2026',
                season: 'Spring',
                termLabel: '2025–2026 Bahar',
                isEditable: false,
              }),
            }
          : { status: 200, body: availability([]) },
    })

    renderApp('/randevular')

    fireEvent.click(await screen.findByRole('button', { name: 'Müsait saatlerim' }))
    const dialog = await screen.findByRole('dialog', { name: 'Müsait saatlerim' })
    const source = await within(dialog).findByLabelText('Başka dönemden kopyala')
    expect(within(source).getAllByRole('option').map((o) => o.textContent)).toEqual(['2025–2026 Bahar'])
    fireEvent.click(within(dialog).getByRole('button', { name: 'Kopyala' }))

    expect(await within(dialog).findByLabelText('Gün 1')).toHaveValue('Thursday')
    expect(within(dialog).getByText(/Saatler forma kopyalandı/)).toBeInTheDocument()
    expect(within(dialog).getByLabelText('Dönem')).toHaveValue('2026-2027|Fall')
  })

  it('shows a past term read-only (8.5)', async () => {
    mockFetch({
      ...advisorSession,
      ...emptyLists,
      'GET /api/availability/me': ({ query }) =>
        query.get('academicYear') === '2025-2026'
          ? {
              status: 200,
              body: availability([{ dayOfWeek: 'Friday', startTime: '09:00:00', endTime: '10:00:00' }], {
                academicYear: '2025-2026',
                season: 'Spring',
                termLabel: '2025–2026 Bahar',
                isEditable: false,
              }),
            }
          : { status: 200, body: availability([]) },
    })

    renderApp('/randevular')

    fireEvent.click(await screen.findByRole('button', { name: 'Müsait saatlerim' }))
    const dialog = await screen.findByRole('dialog', { name: 'Müsait saatlerim' })
    fireEvent.change(await within(dialog).findByLabelText('Dönem'), { target: { value: '2025-2026|Spring' } })

    expect(await within(dialog).findByText(/Geçmiş dönemlerin saatleri değiştirilemez/)).toBeInTheDocument()
    expect(within(dialog).getByRole('list', { name: '2025–2026 Bahar müsait saatleri' })).toHaveTextContent('Cuma · 09:00–10:00')
    expect(within(dialog).queryByRole('button', { name: 'Kaydet' })).not.toBeInTheDocument()
    expect(within(dialog).queryByRole('button', { name: 'Aralık ekle' })).not.toBeInTheDocument()
  })

  it('lists appointments outside availability with propose and cancel actions', async () => {
    let body: unknown
    mockFetch({
      ...advisorSession,
      'GET /api/appointments': ({ query }: { query: URLSearchParams }) =>
        query.get('view') === 'OutsideAvailability'
          ? page([appointment({ id: 9, status: 'Approved', effectiveStatus: 'Approved', canPropose: true, canCancel: true })])
          : page([]),
      'GET /api/appointment-slots': () => ({ status: 200, body: slots }),
      'POST /api/appointments/9/propose': (request) => {
        body = request.body
        return { status: 200, body: appointment({ id: 9, status: 'Proposed', effectiveStatus: 'Proposed' }) }
      },
    })

    renderApp('/randevular')

    const section = (await screen.findByRole('heading', { name: 'Müsait saatlerinizin dışında kalan randevular' })).closest('section')!
    expect(within(section).getByRole('alert')).toHaveTextContent('Öğrenciye yeni saat önerin ya da randevuyu iptal edin')
    expect(await within(section).findByRole('button', { name: 'İptal et' })).toBeInTheDocument()

    fireEvent.click(within(section).getByRole('button', { name: 'Yeni saat öner' }))
    const dialog = await screen.findByRole('dialog', { name: 'Yeni saat öner' })
    expect(dialog).toHaveTextContent('müsait saatlerinizin dışında kaldı')
    fireEvent.click(await within(dialog).findByRole('button', { name: '14:00' }))
    fireEvent.click(within(dialog).getByRole('button', { name: 'Saati öner' }))
    expect(await within(dialog).findByText('Öğrenciye saatin neden değiştiğini kısaca yazın.')).toBeInTheDocument()

    fireEvent.change(within(dialog).getByLabelText('Öğrenciye açıklama'), { target: { value: 'Müsaitliğim değişti' } })
    fireEvent.click(within(dialog).getByRole('button', { name: 'Saati öner' }))
    await vi.waitFor(() => expect(body).toEqual({ date: '2026-10-28', startTime: '14:00:00', note: 'Müsaitliğim değişti' }))
  })

  it('hides the outside availability section when there is nothing to fix', async () => {
    mockFetch({ ...advisorSession, ...emptyLists })

    renderApp('/randevular')

    expect(await screen.findByRole('heading', { name: 'Bekleyen talepler' })).toBeInTheDocument()
    expect(await screen.findByText('Geçmiş randevu yok.')).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Müsait saatlerinizin dışında kalan randevular' })).not.toBeInTheDocument()
  })
})

describe('randevu metinleri', () => {
  it('formats week ranges and slots', () => {
    expect(weekRangeLabel('2026-10-26')).toBe('26 – 30 Ekim 2026')
    expect(weekRangeLabel('2026-11-30')).toBe('30 Kasım – 4 Aralık 2026')
    expect(weekRangeLabel('2026-12-28')).toBe('28 Aralık 2026 – 1 Ocak 2027')
    expect(formatSlotLong('2026-10-28', '14:00:00', '14:20:00')).toBe('Çarşamba 28 Ekim, 14:00–14:20')
  })

  it('builds status badges', () => {
    const base = { timeChanged: false, date: '2026-09-23', cancelledByRole: null }
    expect(appointmentBadge({ ...base, effectiveStatus: 'Approved' })).toEqual({ label: 'Onaylandı', tone: 'success' })
    expect(appointmentBadge({ ...base, effectiveStatus: 'Proposed', timeChanged: true })).toEqual({ label: 'Saat değişti → 23 Eyl', tone: 'warning' })
    expect(appointmentBadge({ ...base, effectiveStatus: 'Expired' }).label).toBe('Süresi doldu')
    expect(appointmentBadge({ ...base, effectiveStatus: 'AwaitingOutcome' }).label).toBe('Sonuç bekliyor')
    expect(appointmentBadge({ ...base, effectiveStatus: 'Cancelled', cancelledByRole: 'System' }).label).toBe('İptal (danışman değişti)')
    expect(appointmentBadge({ ...base, effectiveStatus: 'Completed' }).tone).toBe('neutral')
  })

  it('labels the response note by its author', () => {
    const byStudent = { status: 'Cancelled', cancelledByRole: 'Student' } as const
    const byAdvisor = { status: 'Cancelled', cancelledByRole: 'Advisor' } as const
    const rejected = { status: 'Rejected', cancelledByRole: null } as const
    expect(responseNoteLabel(byStudent, 'student')).toBe('Açıklamanız')
    expect(responseNoteLabel(byAdvisor, 'student')).toBe('Danışman notu')
    expect(responseNoteLabel(rejected, 'student')).toBe('Danışman notu')
    expect(responseNoteLabel(byStudent, 'advisor')).toBe('Öğrencinin açıklaması')
    expect(responseNoteLabel(byAdvisor, 'advisor')).toBe('Notunuz')
    expect(responseNoteLabel(rejected, 'advisor')).toBe('Notunuz')
  })

  it('round-trips the meeting note link and ignores invalid values', () => {
    const path = newNotePath({ studentId: 5, date: '2026-11-19', meetingType: 'Online', topic: 'Internship' })
    expect(newNoteValuesFrom(new URLSearchParams(path.split('?')[1]))).toEqual({
      meetingDate: '2026-11-19',
      meetingType: 'Online',
      topic: 'Internship',
    })
    expect(newNoteValuesFrom(new URLSearchParams('not=yeni&tarih=dün&tur=Uçak&konu=x'))).toEqual({
      meetingDate: undefined,
      meetingType: undefined,
      topic: undefined,
    })
    expect(newNoteValuesFrom(new URLSearchParams('tarih=2026-11-19'))).toBeUndefined()
  })

  it('computes the date filter ranges (both ends inclusive)', () => {
    expect(addDaysIso('2026-03-03', -7)).toBe('2026-02-24')
    expect(addDaysIso('2026-01-01', -1)).toBe('2025-12-31')
    const custom = { from: '', to: '' }
    expect(appointmentDateRange('all', custom, '2026-12-03')).toEqual({})
    expect(appointmentDateRange('last7', custom, '2026-12-03')).toEqual({ from: '2026-11-26', to: '2026-12-03' })
    expect(appointmentDateRange('last30', custom, '2026-12-03')).toEqual({ from: '2026-11-03', to: '2026-12-03' })
    // Tarih aralığında boş uç sınırsızdır
    expect(appointmentDateRange('custom', { from: '2026-11-01', to: '' }, '2026-12-03')).toEqual({ from: '2026-11-01', to: undefined })
  })
})

describe('Haftalık takvim (Salı revizyonu, madde 5)', () => {
  const monday = mondayOf(todayIsoDate())
  const wednesday = addDaysIso(monday, 2)
  const nextMonday = addDaysIso(monday, 7)
  const calendarHandlers = (approvedOn = monday) => ({
    ...advisorSession,
    'GET /api/availability/me': () => ({
      status: 200,
      body: availability([{ dayOfWeek: 'Monday', startTime: '09:00:00', endTime: '12:00:00' }]),
    }),
    'GET /api/appointments': ({ query }: { query: URLSearchParams }) =>
      query.get('from') === monday
        ? page([
            appointment({ id: 1, date: approvedOn, startTime: '10:00:00', endTime: '10:20:00' }),
            appointment({
              id: 2,
              date: wednesday,
              startTime: '14:00:00',
              endTime: '14:20:00',
              studentFirstName: 'Elif',
              studentLastName: 'Demir',
              status: 'Pending',
              effectiveStatus: 'Pending',
              canApprove: true,
              canPropose: true,
              canReject: true,
            }),
            appointment({ id: 3, date: wednesday, status: 'Cancelled', effectiveStatus: 'Cancelled', studentFirstName: 'Gizli' }),
          ])
        : page([]),
  })

  it('switches between list and weekly calendar and shows availability and coloured boxes with text', async () => {
    const calls = mockFetch(calendarHandlers())
    renderApp('/randevular')

    fireEvent.click(await screen.findByRole('button', { name: 'Haftalık takvim' }))
    expect(screen.getByRole('button', { name: 'Haftalık takvim' })).toHaveAttribute('aria-pressed', 'true')

    const mondayColumn = await screen.findByRole('group', { name: new RegExp(`^Pazartesi`) })
    expect(within(mondayColumn).getByTitle('Müsait: 09:00–12:00')).toBeInTheDocument()
    expect(within(mondayColumn).getByRole('button', { name: /10:00 Mehmet Yılmaz, Onaylandı/ })).toBeInTheDocument()
    const wednesdayColumn = screen.getByRole('group', { name: /^Çarşamba/ })
    expect(within(wednesdayColumn).getByRole('button', { name: /14:00 Elif Demir, Onay bekliyor/ })).toBeInTheDocument()
    // İptal edilen randevu takvimde yer kaplamaz
    expect(screen.queryByText('Gizli Yılmaz')).not.toBeInTheDocument()

    // Hafta değiştirme
    fireEvent.click(screen.getByRole('button', { name: 'Sonraki hafta' }))
    await vi.waitFor(() => expect(calls.some((c) => c.key === 'GET /api/appointments' && c.query.get('from') === nextMonday)).toBe(true))
    expect(await screen.findByText('Bu hafta randevu yok.')).toBeInTheDocument()
  })

  it('opens approve and time change from a box', async () => {
    const calls = mockFetch({
      ...calendarHandlers(),
      'POST /api/appointments/2/approve': () => ({ status: 200, body: appointment({ id: 2, status: 'Approved', effectiveStatus: 'Approved' }) }),
    })
    renderApp('/randevular?gorunum=takvim')

    fireEvent.click(await screen.findByRole('button', { name: /14:00 Elif Demir/ }))
    const dialog = screen.getByRole('dialog', { name: 'Elif Demir' })
    expect(within(dialog).getByRole('button', { name: 'Başka saat öner' })).toBeInTheDocument()
    expect(within(dialog).getByRole('button', { name: 'Reddet' })).toBeInTheDocument()

    fireEvent.click(within(dialog).getByRole('button', { name: 'Onayla' }))
    await vi.waitFor(() => expect(calls.some((c) => c.key === 'POST /api/appointments/2/approve')).toBe(true))
    expect(screen.queryByRole('dialog', { name: 'Elif Demir' })).not.toBeInTheDocument()

    fireEvent.click(screen.getByRole('button', { name: /14:00 Elif Demir/ }))
    fireEvent.click(within(screen.getByRole('dialog', { name: 'Elif Demir' })).getByRole('button', { name: 'Başka saat öner' }))
    expect(await screen.findByRole('dialog', { name: /saat öner/i })).toBeInTheDocument()
  })
})
