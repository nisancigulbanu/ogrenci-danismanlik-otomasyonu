import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import type { Appointment, MeetingNote, MeetingNoteList, StudentDetail } from '../../api/types'
import { addDaysIso } from '../../lib/appointments'
import { todayIsoDate } from '../../lib/format'
import { mockFetch, renderApp, session, emptyDocumentsHandler, emptyAppointmentsHandler } from '../../test/utils'

const advisorSession = { 'POST /api/auth/refresh': () => ({ status: 200, body: session() }) }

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

function note(overrides: Partial<MeetingNote> = {}): MeetingNote {
  return {
    id: 1,
    studentId: 1,
    meetingDate: '2026-10-14',
    meetingType: 'InPerson',
    topic: 'AcademicStatus',
    summary: "GANO'nun 2.00 altına düştüğü konuşuldu.",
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
    canEdit: true,
    canDelete: true,
    discussedAlertIds: [],
    ...overrides,
  }
}

function list(items: MeetingNote[], overrides: Partial<MeetingNoteList> = {}): MeetingNoteList {
  return { items, totalCount: items.length, page: 1, pageSize: 10, canCreate: true, ...overrides }
}

function renderDetail(notes: MeetingNoteList, extra: Parameters<typeof mockFetch>[0] = {}, path = '/ogrencilerim/1') {
  const calls = mockFetch({
    ...advisorSession,
    'GET /api/students/1': () => ({ status: 200, body: detail }),
    'GET /api/students/1/meeting-notes': () => ({ status: 200, body: notes }),
    'GET /api/students/1/alerts': () => ({ status: 200, body: { items: [], followUp: null, gpaThreshold: 2 } }),
    ...emptyDocumentsHandler,
    ...emptyAppointmentsHandler,
    ...extra,
  })
  renderApp(path)
  return calls
}

// Zaman çizelgesi (ol) öğeleri; sayfadaki diğer listeler (OBS durum rozetleri) önce yüklenebildiği için ol öğeleri beklenir
const timeline = () =>
  waitFor(() => {
    const items = screen.getAllByRole('listitem').filter((li) => li.closest('ol'))
    if (items.length === 0) throw new Error('Zaman çizelgesi henüz yüklenmedi')
    return items
  })

describe('Görüşme notları zaman çizelgesi', () => {
  it('shows notes like the design with badges and text for colour meaning', async () => {
    renderDetail(
      list([
        note({
          decision: 'Haftalık çalışma planı hazırlanacak.',
          nextStep: 'Planı getirecek.',
          isSharedWithStudent: true,
          requiresFollowUp: true,
          followUpReason: 'GANO düşüşü izlenecek.',
          nextMeetingDate: '2026-10-28',
        }),
        note({ id: 2, meetingDate: '2026-09-23', meetingType: 'Online', topic: 'CourseSelection', canDelete: false }),
        note({ id: 3, meetingDate: '2026-03-12', topic: 'Internship', isByFormerAdvisor: true, advisorName: 'Dr. Ali Veli', canEdit: false, canDelete: false }),
      ]),
    )

    expect(await screen.findByText('Görüşme notları (3)')).toBeInTheDocument()
    const [first, second, third] = await timeline()

    expect(first).toHaveTextContent('14 Eki 2026')
    expect(within(first).getByText('Yüz yüze')).toBeInTheDocument()
    expect(within(first).getByText('Akademik durum')).toBeInTheDocument()
    expect(within(first).getByText('Öğrenciyle paylaşıldı')).toBeInTheDocument()
    expect(within(first).getByText('Takip · 28 Eki 2026')).toBeInTheDocument()
    expect(first).toHaveTextContent('Alınan karar: Haftalık çalışma planı hazırlanacak.')
    expect(first).toHaveTextContent('Sonraki adım: Planı getirecek.')
    expect(first).toHaveTextContent('Takip nedeni: GANO düşüşü izlenecek.')
    expect(second).not.toHaveTextContent('Takip nedeni')

    // Butonlar sunucunun verdiği yetkiye göre
    expect(within(first).getByRole('button', { name: /Düzenle/ })).toBeInTheDocument()
    expect(within(first).getByRole('button', { name: /Sil/ })).toBeInTheDocument()
    expect(within(second).getByText('Online')).toBeInTheDocument()
    expect(within(first).getByText(/^Yazan: /)).toBeInTheDocument()     // her notta yazarın unvanı ve adı
    expect(within(second).getByRole('button', { name: /Düzenle/ })).toBeInTheDocument()
    expect(within(second).queryByRole('button', { name: /Sil/ })).not.toBeInTheDocument()
    expect(within(third).getByText('Önceki danışman: Dr. Ali Veli')).toBeInTheDocument()
    // Önceki danışmanın notu düzenlenemez; yalnızca tutanak indirilebilir (Salı revizyonu, madde 4)
    expect(within(third).getAllByRole('button').map((b) => b.textContent)).toEqual([expect.stringContaining('Tutanak indir (PDF)')])

    expect(screen.getByRole('button', { name: 'Not ekle' })).toBeInTheDocument()
  })

  it('downloads the minutes of one meeting and all minutes as pdf or zip', async () => {
    vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: vi.fn(() => 'blob:sahte'), revokeObjectURL: vi.fn() }))
    const calls = renderDetail(list([note({ id: 7, meetingDate: '2026-10-14' })]), {
      'GET /api/meeting-notes/7/minutes': () => ({ status: 200, body: 'pdf' }),
      'GET /api/students/1/meeting-notes/minutes': () => ({ status: 200, body: 'pdf' }),
    })
    const [entry] = await timeline()

    await userEvent.click(within(entry).getByRole('button', { name: /Tutanak indir \(PDF\)/ }))
    await waitFor(() => expect(calls.some((c) => c.key === 'GET /api/meeting-notes/7/minutes')).toBe(true))

    await userEvent.click(screen.getByRole('button', { name: 'Tüm tutanaklar (PDF)' }))
    await userEvent.click(screen.getByRole('button', { name: 'Tüm tutanakları ZIP olarak indir' }))
    await waitFor(() => {
      const all = calls.filter((c) => c.key === 'GET /api/students/1/meeting-notes/minutes')
      expect(all.map((c) => c.query.get('format'))).toEqual([null, 'zip'])
    })
    vi.unstubAllGlobals()
  })

  it('hides "Not ekle" when the server does not allow creating and shows empty state', async () => {
    renderDetail(list([], { canCreate: false }))

    expect(await screen.findByText('Henüz görüşme notu yok.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Not ekle' })).not.toBeInTheDocument()
  })

  it('validates and adds a note, then refreshes the timeline', async () => {
    let notes = list([])
    const posted: unknown[] = []
    const calls = renderDetail(notes, {
      'GET /api/students/1/meeting-notes': () => ({ status: 200, body: notes }),
      'POST /api/students/1/meeting-notes': ({ body }) => {
        posted.push(body)
        notes = list([note({ summary: 'Ders seçimi konuşuldu.' })])
        return { status: 201, body: notes.items[0] }
      },
    })

    await userEvent.click(await screen.findByRole('button', { name: 'Not ekle' }))
    const dialog = screen.getByRole('dialog', { name: 'Görüşme notu ekle' })
    expect(within(dialog).getByLabelText('Görüşme tarihi')).toHaveValue(todayIsoDate())

    // Boş özetle gönderilmez
    await userEvent.click(within(dialog).getByRole('button', { name: 'Notu kaydet' }))
    expect(within(dialog).getByText('Görüşme özetini yazın.')).toBeInTheDocument()
    expect(posted).toHaveLength(0)

    await userEvent.selectOptions(within(dialog).getByLabelText('Görüşme türü'), 'Online')
    await userEvent.selectOptions(within(dialog).getByLabelText('Konu'), 'CourseSelection')
    await userEvent.type(within(dialog).getByLabelText('Görüşme özeti'), '  Ders seçimi konuşuldu.  ')
    await userEvent.type(within(dialog).getByLabelText('Alınan karar (isteğe bağlı)'), 'BM305 alınacak.')
    await userEvent.click(within(dialog).getByLabelText('Öğrenciyle paylaş'))

    // Takip kutusu tarih alanını açar
    expect(within(dialog).queryByLabelText('Sonraki görüşme tarihi (isteğe bağlı)')).not.toBeInTheDocument()
    await userEvent.click(within(dialog).getByLabelText('Takip gerekiyor'))
    await userEvent.type(within(dialog).getByLabelText('Sonraki görüşme tarihi (isteğe bağlı)'), '2099-01-10')

    // 8.1: takip işaretlenince neden zorunlu
    await userEvent.click(within(dialog).getByRole('button', { name: 'Notu kaydet' }))
    expect(within(dialog).getByText('Takip nedenini yazın.')).toBeInTheDocument()
    expect(posted).toHaveLength(0)
    await userEvent.type(within(dialog).getByLabelText('Takip nedeni'), '  Ders yükü fazla  ')

    await userEvent.click(within(dialog).getByRole('button', { name: 'Notu kaydet' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(posted[0]).toEqual({
      meetingDate: todayIsoDate(),
      meetingType: 'Online',
      topic: 'CourseSelection',
      summary: 'Ders seçimi konuşuldu.',
      decision: 'BM305 alınacak.',
      nextStep: null,
      isSharedWithStudent: true,
      requiresFollowUp: true,
      followUpReason: 'Ders yükü fazla',
      nextMeetingDate: '2099-01-10',
      discussedAlertIds: [],
    })
    expect(await screen.findByText('Görüşme notları (1)')).toBeInTheDocument()
    expect(calls.filter((c) => c.key === 'GET /api/students/1/meeting-notes')).toHaveLength(2)
  })

  it('shows the server message when saving fails', async () => {
    renderDetail(list([]), {
      'POST /api/students/1/meeting-notes': () => ({ status: 403, body: { title: 'Bu öğrencinin görüşme notlarına erişim yetkiniz yok.' } }),
    })

    await userEvent.click(await screen.findByRole('button', { name: 'Not ekle' }))
    const dialog = screen.getByRole('dialog')
    await userEvent.type(within(dialog).getByLabelText('Görüşme özeti'), 'Özet')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Notu kaydet' }))

    expect(await within(dialog).findByRole('alert')).toHaveTextContent('Bu öğrencinin görüşme notlarına erişim yetkiniz yok.')
  })

  it('edits a note with the form pre-filled', async () => {
    const sent: unknown[] = []
    renderDetail(list([note({ requiresFollowUp: true, nextMeetingDate: '2026-10-28', decision: 'Eski karar' })]), {
      'PUT /api/meeting-notes/1': ({ body }) => {
        sent.push(body)
        return { status: 200, body: note() }
      },
    })

    const [entry] = await timeline()
    await userEvent.click(within(entry).getByRole('button', { name: /Düzenle/ }))
    const dialog = screen.getByRole('dialog', { name: 'Görüşme notunu düzenle' })
    expect(within(dialog).getByLabelText('Görüşme tarihi')).toHaveValue('2026-10-14')
    expect(within(dialog).getByLabelText('Takip gerekiyor')).toBeChecked()
    expect(within(dialog).getByLabelText('Sonraki görüşme tarihi (isteğe bağlı)')).toHaveValue('2026-10-28')

    // Takip kaldırılınca sonraki görüşme tarihi gönderilmez
    await userEvent.click(within(dialog).getByLabelText('Takip gerekiyor'))
    await userEvent.clear(within(dialog).getByLabelText('Alınan karar (isteğe bağlı)'))
    await userEvent.click(within(dialog).getByRole('button', { name: 'Değişiklikleri kaydet' }))

    await waitFor(() => expect(sent).toHaveLength(1))
    expect(sent[0]).toMatchObject({ meetingDate: '2026-10-14', requiresFollowUp: false, nextMeetingDate: null, decision: null })
  })

  it('asks for confirmation before deleting and shows server refusal', async () => {
    let deleteCalls = 0
    renderDetail(list([note()]), {
      'DELETE /api/meeting-notes/1': () => {
        deleteCalls++
        return { status: 403, body: { title: 'Not yalnızca oluşturulduktan sonraki 24 saat içinde silinebilir; bu notu düzenleyebilirsiniz.' } }
      },
    })

    const [entry] = await timeline()
    await userEvent.click(within(entry).getByRole('button', { name: /Sil/ }))
    const dialog = screen.getByRole('dialog', { name: 'Görüşme notunu sil' })
    expect(dialog).toHaveTextContent('14 Eki 2026 tarihli görüşme notu kalıcı olarak silinecek.')

    await userEvent.click(within(dialog).getByRole('button', { name: 'Vazgeç' }))
    expect(deleteCalls).toBe(0)

    await userEvent.click(within(entry).getByRole('button', { name: /Sil/ }))
    await userEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Notu sil' }))
    expect(await within(screen.getByRole('dialog')).findByRole('alert')).toHaveTextContent('24 saat')
    expect(deleteCalls).toBe(1)
  })

  it('deletes a note after confirmation', async () => {
    let notes = list([note()])
    renderDetail(notes, {
      'GET /api/students/1/meeting-notes': () => ({ status: 200, body: notes }),
      'DELETE /api/meeting-notes/1': () => {
        notes = list([])
        return { status: 204 }
      },
    })

    const [entry] = await timeline()
    await userEvent.click(within(entry).getByRole('button', { name: /Sil/ }))
    await userEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Notu sil' }))

    expect(await screen.findByText('Henüz görüşme notu yok.', { exact: false })).toBeInTheDocument()
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('requires topicTitle when topic is Other and renders it on the timeline', async () => {
    const posted: unknown[] = []
    renderDetail(list([note({ topic: 'Other', topicTitle: 'Çift anadal başvurusu' })]), {
      'POST /api/students/1/meeting-notes': ({ body }) => {
        posted.push(body)
        return { status: 201, body: note({ id: 9, topic: 'Other', topicTitle: 'Yatay geçiş durumu' }) }
      },
    })

    const [entry] = await timeline()
    expect(entry).toHaveTextContent('Diğer: Çift anadal başvurusu')

    await userEvent.click(screen.getByRole('button', { name: 'Not ekle' }))
    const dialog = screen.getByRole('dialog', { name: 'Görüşme notu ekle' })
    await userEvent.selectOptions(within(dialog).getByLabelText('Konu'), 'Other')
    await userEvent.type(within(dialog).getByLabelText('Görüşme özeti'), 'Yatay geçiş konuşuldu.')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Notu kaydet' }))
    expect(within(dialog).getByText('"Diğer" konusu için kısa bir konu başlığı yazın.')).toBeInTheDocument()
    expect(posted).toHaveLength(0)

    await userEvent.type(within(dialog).getByLabelText('Konu başlığı'), '  Yatay geçiş durumu  ')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Notu kaydet' }))

    await waitFor(() => expect(posted).toHaveLength(1))
    expect(posted[0]).toMatchObject({ topic: 'Other', topicTitle: 'Yatay geçiş durumu' })
  })
})

describe('Öğrenci listesi son görüşme sütunu', () => {
  it('shows the last meeting date or "Görüşme yok"', async () => {
    const base = {
      studentNumber: '220201034', firstName: 'Mehmet', lastName: 'Yılmaz', classYear: 3, status: 'Active' as const,
      isActive: true, gpa: 2.5, totalEcts: 128, advisorName: 'Dr. Öğr. Üyesi Ayşe Kaya',
    }
    mockFetch({
      ...advisorSession,
      'GET /api/students': () => ({
        status: 200,
        body: {
          items: [
            { ...base, id: 1, lastMeetingDate: '2026-10-14' },
            { ...base, id: 2, firstName: 'Elif', lastName: 'Işık', lastMeetingDate: null },
          ],
          totalCount: 2, page: 1, pageSize: 20,
        },
      }),
    })

    renderApp('/ogrencilerim')

    expect(await screen.findByRole('columnheader', { name: 'Son görüşme' })).toBeInTheDocument()
    expect(screen.getByText('14 Eki 2026').closest('tr')).toHaveTextContent('Mehmet Yılmaz')
    expect(screen.getByText('Görüşme yok').closest('tr')).toHaveTextContent('Elif Işık')
  })
})

describe('randevudan görüşme notu', () => {
  it('opens the new note form prefilled from a completed appointment link', async () => {
    renderDetail(list([]), {}, '/ogrencilerim/1?not=yeni&tarih=2026-11-19&tur=Online&konu=Internship')

    const dialog = await screen.findByRole('dialog', { name: 'Görüşme notu ekle' })
    expect(within(dialog).getByLabelText('Görüşme tarihi')).toHaveValue('2026-11-19')
    expect(within(dialog).getByLabelText('Görüşme türü')).toHaveValue('Online')
    expect(within(dialog).getByLabelText('Konu')).toHaveValue('Internship')

    // Form kapanınca adresteki değerler temizlenir; sayfa yenilense form yeniden açılmaz
    await userEvent.click(within(dialog).getByRole('button', { name: 'Vazgeç' }))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('opens the prefilled form from the appointments card on the already open detail page', async () => {
    const completed: Appointment = {
      id: 7, studentId: 1, studentNumber: '220201034', studentFirstName: 'Mehmet', studentLastName: 'Yılmaz',
      advisorName: 'Dr. Öğr. Üyesi Ayşe Kaya', date: '2026-11-23', startTime: '10:40:00', endTime: '11:00:00',
      requestedDate: '2026-11-23', requestedStartTime: '10:40:00', timeChanged: false, meetingType: 'Online',
      topic: 'Internship', topicTitle: null, description: null, responseNote: null, status: 'Completed', effectiveStatus: 'Completed',
      cancelledByRole: null, createdAt: '2026-11-20T09:00:00Z', respondedAt: '2026-11-20T10:00:00Z',
      canApprove: false, canReject: false, canPropose: false, canAccept: false, canCancel: false, canMarkOutcome: true,
    }
    renderDetail(list([]), {
      'GET /api/appointments': () => ({ status: 200, body: { items: [completed], totalCount: 1, page: 1, pageSize: 5 } }),
    })

    // Sayfa zaten açıkken bağlantı yalnızca adresi değiştirir; form yine de açılmalı
    const card = (await screen.findByRole('heading', { name: 'Randevular' })).closest('section')!
    await userEvent.click(await within(card).findByRole('link', { name: 'Görüşme notu yaz' }))

    const dialog = await screen.findByRole('dialog', { name: 'Görüşme notu ekle' })
    expect(within(dialog).getByLabelText('Görüşme tarihi')).toHaveValue('2026-11-23')
    expect(within(dialog).getByLabelText('Görüşme türü')).toHaveValue('Online')
    expect(within(dialog).getByLabelText('Konu')).toHaveValue('Internship')

    // Kapatıp aynı bağlantıya yeniden tıklayınca tekrar açılır
    await userEvent.click(within(dialog).getByRole('button', { name: 'Vazgeç' }))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    await userEvent.click(within(card).getByRole('link', { name: 'Görüşme notu yaz' }))
    expect(await screen.findByRole('dialog', { name: 'Görüşme notu ekle' })).toBeInTheDocument()
  })
})

describe('not formunda geçmiş görüşmelerden seçim', () => {
  const appointment = (overrides: Partial<Appointment>): Appointment => ({
    id: 1, studentId: 1, studentNumber: '220201034', studentFirstName: 'Mehmet', studentLastName: 'Yılmaz',
    advisorName: 'Dr. Öğr. Üyesi Ayşe Kaya', date: '2026-11-23', startTime: '10:40:00', endTime: '11:00:00',
    requestedDate: '2026-11-23', requestedStartTime: '10:40:00', timeChanged: false, meetingType: 'Online',
    topic: 'Internship', topicTitle: null, description: null, responseNote: null, status: 'Completed', effectiveStatus: 'Completed',
    cancelledByRole: null, createdAt: '2026-11-20T09:00:00Z', respondedAt: '2026-11-20T10:00:00Z',
    canApprove: false, canReject: false, canPropose: false, canAccept: false, canCancel: false, canMarkOutcome: false,
    ...overrides,
  })

  it('lists held meetings with this student and fills date, type and topic on click', async () => {
    const items = [
      appointment({ id: 3, date: '2026-11-23', startTime: '10:40:00', meetingType: 'Online', topic: 'Internship' }),
      appointment({ id: 2, date: '2026-11-16', startTime: '14:00:00', meetingType: 'InPerson', topic: 'CourseSelection', status: 'Approved', effectiveStatus: 'AwaitingOutcome' }),
      appointment({ id: 1, date: '2026-11-09', startTime: '09:00:00', status: 'NoShow', effectiveStatus: 'NoShow' }),
      appointment({ id: 4, date: '2026-11-02', startTime: '11:00:00', status: 'Cancelled', effectiveStatus: 'Cancelled' }),
    ]
    const calls = renderDetail(list([note({ meetingDate: '2026-11-16' })]), {
      'GET /api/appointments': () => ({ status: 200, body: { items, totalCount: items.length, page: 1, pageSize: 50 } }),
    })

    await userEvent.click(await screen.findByRole('button', { name: 'Not ekle' }))
    const dialog = screen.getByRole('dialog', { name: 'Görüşme notu ekle' })
    const group = await within(dialog).findByRole('group', { name: 'Bu öğrenciyle yapılan görüşmeler' })

    // Yalnızca yapılmış (tamamlandı / sonucu bekleyen) görüşmeler; gelmedi ve iptal listede yok
    const buttons = within(group).getAllByRole('button')
    expect(buttons).toHaveLength(2)
    expect(buttons[0]).toHaveTextContent('23 Kas 2026, 10:40')
    expect(buttons[1]).toHaveTextContent('16 Kas 2026, 14:00')
    expect(buttons[1]).toHaveTextContent('Not var · düzenlemek için seçin')
    expect(buttons[0]).not.toHaveTextContent('Not var')

    await userEvent.click(buttons[0])
    expect(within(dialog).getByLabelText('Görüşme tarihi')).toHaveValue('2026-11-23')
    expect(within(dialog).getByLabelText('Görüşme türü')).toHaveValue('Online')
    expect(within(dialog).getByLabelText('Konu')).toHaveValue('Internship')
    expect(buttons[0]).toHaveAttribute('aria-pressed', 'true')

    // Sorgu bu öğrenci için ve bugüne kadar
    const call = calls.find((c) => c.key === 'GET /api/appointments' && c.query.get('view') === 'All' && c.query.get('pageSize') === '50')!
    expect(call.query.get('studentId')).toBe('1')
    expect(call.query.get('to')).toBe(todayIsoDate())
  })

  it('opens the existing note when a meeting that has a note is picked and updates it', async () => {
    const items = [
      appointment({ id: 3, date: '2026-11-23', startTime: '10:40:00', meetingType: 'Online', topic: 'Internship' }),
      appointment({ id: 2, date: '2026-11-16', startTime: '14:00:00', meetingType: 'InPerson', topic: 'CourseSelection' }),
    ]
    const existing = note({ id: 9, meetingDate: '2026-11-16', topic: 'CourseSelection', summary: 'Seçmeli dersler konuşuldu.', decision: 'BM401 alınacak.', isSharedWithStudent: true })
    const put: unknown[] = []
    let posted = 0
    renderDetail(list([existing]), {
      'GET /api/appointments': () => ({ status: 200, body: { items, totalCount: items.length, page: 1, pageSize: 50 } }),
      'PUT /api/meeting-notes/9': ({ body }) => {
        put.push(body)
        return { status: 200, body: existing }
      },
      'POST /api/students/1/meeting-notes': () => {
        posted++
        return { status: 201, body: existing }
      },
    })

    await userEvent.click(await screen.findByRole('button', { name: 'Not ekle' }))
    const group = await screen.findByRole('group', { name: 'Bu öğrenciyle yapılan görüşmeler' })
    const [withoutNote, withNote] = within(group).getAllByRole('button')

    // Notu olan görüşme: notun içeriği forma gelir, pencere düzenlemeye döner
    await userEvent.click(withNote)
    const dialog = screen.getByRole('dialog', { name: 'Görüşme notunu düzenle' })
    expect(within(dialog).getByLabelText('Görüşme tarihi')).toHaveValue('2026-11-16')
    expect(within(dialog).getByLabelText('Görüşme özeti')).toHaveValue('Seçmeli dersler konuşuldu.')
    expect(within(dialog).getByLabelText('Alınan karar (isteğe bağlı)')).toHaveValue('BM401 alınacak.')
    expect(within(dialog).getByLabelText('Öğrenciyle paylaş')).toBeChecked()
    expect(withNote).toHaveAttribute('aria-pressed', 'true')

    // Notu olmayan görüşmeye geçince yeni nota döner, önceki notun metni taşınmaz
    await userEvent.click(withoutNote)
    const fresh = screen.getByRole('dialog', { name: 'Görüşme notu ekle' })
    expect(within(fresh).getByLabelText('Görüşme özeti')).toHaveValue('')
    expect(within(fresh).getByLabelText('Görüşme tarihi')).toHaveValue('2026-11-23')

    // Yeniden notu olana dönüp güncelle: PUT gider, yeni not oluşturulmaz
    await userEvent.click(withNote)
    const edit = screen.getByRole('dialog', { name: 'Görüşme notunu düzenle' })
    await userEvent.type(within(edit).getByLabelText('Sonraki adım (isteğe bağlı)'), 'Kayıt haftası kontrol')
    await userEvent.click(within(edit).getByRole('button', { name: 'Değişiklikleri kaydet' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(put).toHaveLength(1)
    expect(put[0]).toMatchObject({ meetingDate: '2026-11-16', summary: 'Seçmeli dersler konuşuldu.', nextStep: 'Kayıt haftası kontrol' })
    expect(posted).toBe(0)
  })

  it('does not show the list when editing a note', async () => {
    const calls = renderDetail(list([note()]))
    const [entry] = await timeline()
    await userEvent.click(within(entry).getByRole('button', { name: /Düzenle/ }))
    expect(screen.getByRole('dialog', { name: 'Görüşme notunu düzenle' })).toBeInTheDocument()
    expect(screen.queryByRole('group', { name: 'Bu öğrenciyle yapılan görüşmeler' })).not.toBeInTheDocument()
    expect(calls.some((c) => c.key === 'GET /api/appointments' && c.query.get('pageSize') === '50')).toBe(false)
  })
})

describe('öğrenci detayında randevu tarih filtresi', () => {
  it('sends the selected range to the server and resets to the first page', async () => {
    const calls = renderDetail(list([]))
    const card = (await screen.findByRole('heading', { name: 'Randevular' })).closest('section')!
    expect(await within(card).findByText('Henüz randevu yok.')).toBeInTheDocument()
    const appointmentCalls = () => calls.filter((c) => c.key === 'GET /api/appointments')
    // Varsayılan "Tümü": tarih gönderilmez
    expect(appointmentCalls().at(-1)!.query.get('from')).toBeNull()

    await userEvent.selectOptions(within(card).getByLabelText('Tarih'), 'Son 7 gün')

    const today = todayIsoDate()
    await waitFor(() => expect(appointmentCalls().at(-1)!.query.get('from')).toBe(addDaysIso(today, -7)))
    const last = appointmentCalls().at(-1)!.query
    expect(last.get('to')).toBe(today)
    expect(last.get('studentId')).toBe('1')
    expect(last.get('page')).toBe('1')
    expect(await within(card).findByText('Bu tarih aralığında randevu yok.')).toBeInTheDocument()
  })

  it('shows an error and does not query when the custom range is reversed', async () => {
    const calls = renderDetail(list([]))
    const card = (await screen.findByRole('heading', { name: 'Randevular' })).closest('section')!
    await within(card).findByText('Henüz randevu yok.')

    await userEvent.selectOptions(within(card).getByLabelText('Tarih'), 'Tarih aralığı')
    fireEvent.change(within(card).getByLabelText('Başlangıç'), { target: { value: '2026-11-20' } })
    fireEvent.change(within(card).getByLabelText('Bitiş'), { target: { value: '2026-11-10' } })

    expect(await within(card).findByText('Bitiş tarihi başlangıç tarihinden önce olamaz.')).toBeInTheDocument()
    expect(calls.some((c) => c.key === 'GET /api/appointments' && c.query.get('to') === '2026-11-10')).toBe(false)

    fireEvent.change(within(card).getByLabelText('Bitiş'), { target: { value: '2026-11-30' } })
    await waitFor(() =>
      expect(calls.some((c) => c.key === 'GET /api/appointments' && c.query.get('from') === '2026-11-20' && c.query.get('to') === '2026-11-30')).toBe(true),
    )
  })
})

describe('öğrenci detayında belgeler', () => {
  it('shows the student documents with review actions', async () => {
    const calls = renderDetail(list([]), {
      'GET /api/documents': () => ({
        status: 200,
        body: {
          items: [
            {
              id: 5, studentId: 1, studentNumber: '220201034', studentFirstName: 'Mehmet', studentLastName: 'Yılmaz',
              type: 'Internship', description: null, fileName: 'staj_kabul.pdf', contentType: 'application/pdf', sizeBytes: 900,
              uploadedAt: '2026-11-19T09:00:00Z', status: 'Pending', effectiveStatus: 'Pending', reviewNote: null,
              reviewedByName: null, reviewedAt: null, replacesDocumentId: null, replacesFileName: null, replacedByDocumentId: null,
              canReview: true, canDelete: false, canReplace: false,
            },
          ],
          totalCount: 1, page: 1, pageSize: 10, canUpload: false, pendingCount: 0, maxPending: 10,
        },
      }),
    })

    const card = (await screen.findByRole('heading', { name: 'Belgeler' })).closest('section')!
    const row = (await within(card).findAllByRole('row'))[1]!
    expect(row).toHaveTextContent('staj_kabul.pdf')
    expect(row).toHaveTextContent('Bekliyor')
    expect(within(row).getByRole('button', { name: 'İncelendi' })).toBeInTheDocument()
    // Öğrenci detayında yalnızca bu öğrencinin belgeleri istenir; öğrenci sütunu yok
    expect(calls.find((c) => c.key === 'GET /api/documents')!.query.get('studentId')).toBe('1')
    expect(within(card).queryByRole('columnheader', { name: 'Öğrenci' })).not.toBeInTheDocument()
  })
})
