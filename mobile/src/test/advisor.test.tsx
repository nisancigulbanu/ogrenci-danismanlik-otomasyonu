import { router } from 'expo-router'
import { act, fireEvent, renderRouter, screen, waitFor, within } from 'expo-router/testing-library'
import { StyleSheet } from 'react-native'
import { todayIsoDate } from '../lib/format'
import { colors } from '../theme'
import {
  advisorHomeHandlers,
  appointment,
  documentItem,
  documentList,
  meetingNote,
  notification,
  notificationList,
  page,
  slots,
  studentDetail,
  studentDetailHandlers,
  studentListItem,
} from './fixtures'
import { mockFetch, ok, resetMobileState, session, user, type MockResult, type RecordedCall } from './utils'

type Handlers = Record<string, (request: { body: unknown }) => MockResult>

const advisor = user({ userName: 'ayse.kaya', displayName: 'Dr. Öğr. Üyesi Ayşe Kaya', roles: ['Advisor'], studentId: null, advisorId: 1 })

/** Kayıtlı danışman oturumuyla verilen adresi açar. */
async function openAs(url: string, handlers: Handlers = {}) {
  resetMobileState('R0')
  const calls = mockFetch({ ...advisorHomeHandlers, 'POST /api/auth/refresh': () => ok(session(advisor)), ...handlers })
  const app = await renderRouter('./src/app', { initialUrl: url })
  return { app, calls }
}

const count = (calls: RecordedCall[], key: string) => calls.filter((c) => c.key === key).length
const last = (calls: RecordedCall[], key: string) => calls.filter((c) => c.key === key).at(-1)
const colorOf = (element: { props: { style?: unknown } }) => (StyleSheet.flatten(element.props.style as object) as { color?: string } | undefined)?.color

describe('danışman ana sayfası', () => {
  it('shows the KPIs, the attention list with its badge and the documents waiting for review', async () => {
    await openAs('/danisman')

    expect(await screen.findByText('Hoş geldiniz, Ayşe Hoca')).toBeTruthy()
    expect(
      screen.getByText('Önümüzdeki 7 günde 1 randevunuz ve 1 bekleyen talebiniz var · 2 öğrenci dikkat gerektiriyor · 1 takip görüşmesi gecikti'),
    ).toBeTruthy()
    expect(screen.getByLabelText('Danışmanlıktaki öğrenci: 24, OBS')).toBeTruthy()
    expect(screen.getByText('GANO 1.95')).toBeTruthy()
    expect(screen.getByText('+1')).toBeTruthy()
    expect(screen.getByText('Gecikti')).toBeTruthy()
    // 8.1: takip nedeni (dikkat listesi ve planlanan görüşmeler) ve "Diğer" konusunun başlığı
    expect(screen.getAllByText('Takip nedeni: GANO düşüşü izlenecek.')).toHaveLength(2)
    expect(screen.getByText(/Diğer: Çift anadal başvurusu · Online/)).toBeTruthy()
    expect(await screen.findByText('2 belge incelemenizi bekliyor.')).toBeTruthy()
    // Sekme rozeti: bekleyen talep sayısı
    expect(screen.getByLabelText('Randevular, 1 bekleyen talep')).toBeTruthy()
  })

  it('approves a request from the home screen and reloads the panel', async () => {
    const { calls } = await openAs('/danisman', { 'POST /api/appointments/11/approve': () => ok(appointment({ id: 11 })) })

    await fireEvent.press(await screen.findByRole('button', { name: 'Onayla: Zeynep Demir' }))

    await waitFor(() => expect(count(calls, 'GET /api/advisor/dashboard')).toBe(2))
    expect(count(calls, 'POST /api/appointments/11/approve')).toBe(1)
  })

  it('proposes another time: a slot is required, then the chosen slot and note are sent', async () => {
    const { app, calls } = await openAs('/danisman', {
      'GET /api/appointment-slots': () => ok(slots()),
      'POST /api/appointments/11/propose': () => ok(appointment({ id: 11, status: 'Proposed' })),
    })

    await fireEvent.press(await screen.findByRole('button', { name: 'Başka saat öner: Zeynep Demir' }))
    await waitFor(() => expect(app.getPathname()).toBe('/danisman/randevular/oner'))
    expect(await screen.findByText(/Zeynep Demir · 25 Kas 2026, 14:00 için talep/)).toBeTruthy()
    expect(last(calls, 'GET /api/appointment-slots')?.search).toBe('?weekStart=2026-11-25')

    await fireEvent.press(screen.getByRole('button', { name: 'Saati öner' }))
    expect(screen.getByText('Önermek için bir saat seçin.')).toBeTruthy()
    expect(count(calls, 'POST /api/appointments/11/propose')).toBe(0)

    await fireEvent.press(screen.getByRole('button', { name: '10:20, müsait' }))
    await fireEvent.changeText(screen.getByLabelText('Öğrenciye not (isteğe bağlı)'), ' Çarşamba doluyum ')
    await fireEvent.press(screen.getByRole('button', { name: 'Saati öner' }))

    await waitFor(() =>
      expect(last(calls, 'POST /api/appointments/11/propose')?.body).toEqual({ date: '2026-11-23', startTime: '10:20:00', note: 'Çarşamba doluyum' }),
    )
    // Başka sekmeden açılan form gönderilince Randevular listesine dönülür; form sekmede açık kalmaz
    await waitFor(() => expect(app.getPathname()).toBe('/danisman/randevular'))
  })

  it('opens the student detail from the attention list', async () => {
    const { app } = await openAs('/danisman', studentDetailHandlers())

    await fireEvent.press(await screen.findByRole('button', { name: /^Mehmet Yılmaz, GANO 1.95/ }))

    await waitFor(() => expect(app.getPathname()).toBe('/danisman/ogrenciler/1'))
    expect(await screen.findByText('220201034 · Bilgisayar Mühendisliği · 4. sınıf · I. öğretim')).toBeTruthy()
  })
})

describe('öğrencilerim', () => {
  it('sends search and filters to the server and marks a GPA under the threshold', async () => {
    const { calls } = await openAs('/danisman/ogrenciler?durum=dikkat', {
      'GET /api/students': () => ok(page([studentListItem(), studentListItem({ id: 2, firstName: 'Zeynep', lastName: 'Demir', gpa: 3.1, gpaAtRisk: false, requiresAttention: false })])),
    })

    expect(await screen.findByText('2 öğrenci')).toBeTruthy()
    expect(calls.find((c) => c.key === 'GET /api/students')?.search).toContain('status=attention')
    const risky = screen.getByText('GANO 1.95')
    expect(colorOf(risky)).toBe(colors.warning)
    expect(screen.getByText('eşik altı')).toBeTruthy()
    expect(colorOf(screen.getByText('GANO 3.10'))).not.toBe(colors.warning)

    await fireEvent.press(screen.getByRole('radio', { name: '4. sınıf' }))
    await fireEvent.changeText(screen.getByLabelText('Öğrenci ara'), 'Mehmet')
    await waitFor(() => expect(last(calls, 'GET /api/students')?.search).toContain('search=Mehmet'))
    const query = last(calls, 'GET /api/students')?.search ?? ''
    expect(query).toContain('classYear=4')
    expect(query).toContain('status=attention')
  })
})

describe('öğrenci detayı', () => {
  it('shows OBS data with the threshold warning, missing courses, alerts and notes with their badges', async () => {
    await openAs(
      '/danisman/ogrenciler/1',
      studentDetailHandlers([
        meetingNote(),
        meetingNote({ id: 32, canEdit: false, canDelete: false, isSharedWithStudent: false, requiresFollowUp: false, meetingDate: '2026-09-27' }),
        // Bayraklar ayrı ayrı uygulanır: silinebilir ama düzenlenemez
        meetingNote({ id: 33, canEdit: false, canDelete: true, meetingDate: '2026-09-10', isSharedWithStudent: false, requiresFollowUp: false }),
      ]),
    )

    expect(await screen.findByText('220201034 · Bilgisayar Mühendisliği · 4. sınıf · I. öğretim')).toBeTruthy()
    // GANO eşik altında: danışmana turuncu ve metinli (öğrenciye nötr, K-34)
    expect(screen.getByLabelText('GANO: 1.95, 2.00 altı')).toBeTruthy()
    expect(screen.getByLabelText('Son dönem: 2.40')).toBeTruthy()
    expect(colorOf(screen.getByText('1.87'))).toBe(colors.warning)
    expect(screen.getByLabelText('Bu dönem (2026 Güz): 6 AKTS')).toBeTruthy()
    // Ders listesi, devamsızlık ve müfredat kapsam dışıdır (5.9)
    expect(screen.queryByText(/Devamsızlık|Müfredat|aldığı dersler/)).toBeNull()

    expect(await screen.findByText('GANO 2.00 altına düştü')).toBeTruthy()
    expect(screen.getByText('Görüşülmedi')).toBeTruthy()

    expect(await screen.findByText('Öğrenciyle paylaşıldı')).toBeTruthy()
    expect(screen.getByText('Takip · 18 Kas 2026')).toBeTruthy()
    expect(screen.getByText('Takip nedeni: GANO düşüşü izlenecek.')).toBeTruthy()     // 8.1: notta takip nedeni
    expect(screen.getByRole('button', { name: 'Düzenle: 18 Eki 2026 notu' })).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Düzenle: 27 Eyl 2026 notu' })).toBeNull()
    expect(screen.queryByRole('button', { name: 'Sil: 27 Eyl 2026 notu' })).toBeNull()
    expect(screen.getByRole('button', { name: 'Sil: 10 Eyl 2026 notu' })).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Düzenle: 10 Eyl 2026 notu' })).toBeNull()
  })

  it('shows the new OBS fields (education type, education status, can graduate, discipline, over duration) as text badges', async () => {
    await openAs('/danisman/ogrenciler/1', {
      ...studentDetailHandlers(),
      'GET /api/students/1': () =>
        ok(studentDetail({ status: 'Erasmus', educationType: 'Evening', canGraduate: true, hasDisciplinaryPenalty: true, exceedsNormalDuration: true })),
    })

    expect(await screen.findByText(/II\. öğretim/)).toBeTruthy()
    const flags = screen.getByTestId('obs-flags')
    for (const text of ['Erasmus', 'Mezun olabilir', 'Disiplin cezası var', 'Normal öğrenim süresini aştı']) {
      expect(within(flags).getByText(text)).toBeTruthy()
    }
  })

  it('shows only the education status badge for an ordinary active student', async () => {
    await openAs('/danisman/ogrenciler/1', studentDetailHandlers())

    expect(await screen.findByText(/I\. öğretim/)).toBeTruthy()
    expect(within(screen.getByTestId('obs-flags')).getByText('Aktif')).toBeTruthy()
    expect(screen.queryByText('Mezun olabilir')).toBeNull()
    expect(screen.queryByText('Disiplin cezası var')).toBeNull()
  })

  it('reloads every section when the screen is focused again (back from the note form without saving)', async () => {
    const { app, calls } = await openAs('/danisman/ogrenciler/1', studentDetailHandlers())

    await fireEvent.press(await screen.findByRole('button', { name: 'Not ekle' }))
    await waitFor(() => expect(app.getPathname()).toBe('/danisman/ogrenciler/1/not'))
    await act(async () => router.back())

    await waitFor(() => expect(app.getPathname()).toBe('/danisman/ogrenciler/1'))
    await waitFor(() => expect(count(calls, 'GET /api/students/1')).toBe(2))
    expect(count(calls, 'GET /api/students/1/alerts')).toBeGreaterThanOrEqual(2)
    expect(count(calls, 'POST /api/students/1/meeting-notes')).toBe(0)
  })

  it('deletes a note after confirmation', async () => {
    const { calls } = await openAs('/danisman/ogrenciler/1', {
      ...studentDetailHandlers(),
      'DELETE /api/meeting-notes/31': () => ({ status: 204 }),
    })

    await fireEvent.press(await screen.findByRole('button', { name: 'Sil: 18 Eki 2026 notu' }))
    expect(screen.getByText('18 Eki 2026 tarihli görüşme notu silinecek. Bu işlem geri alınamaz.')).toBeTruthy()
    await fireEvent.press(screen.getByRole('button', { name: 'Sil' }))

    await waitFor(() => expect(count(calls, 'DELETE /api/meeting-notes/31')).toBe(1))
    await waitFor(() => expect(count(calls, 'GET /api/students/1/meeting-notes')).toBeGreaterThanOrEqual(2))
  })

  it('reviews documents: "İncelendi" directly, a correction only with a note', async () => {
    const { calls } = await openAs('/danisman/ogrenciler/1', {
      ...studentDetailHandlers(),
      'GET /api/documents': () => ok(documentList([documentItem({ canReview: true, canDelete: false })])),
      'POST /api/documents/5/review': () => ok(documentItem()),
    })

    await fireEvent.press(await screen.findByRole('button', { name: 'İncelendi: staj-kabul.pdf' }))
    await waitFor(() => expect(last(calls, 'POST /api/documents/5/review')?.body).toEqual({ status: 'Reviewed', note: null }))

    await fireEvent.press(screen.getByRole('button', { name: 'Düzeltme iste: staj-kabul.pdf' }))
    await fireEvent.press(screen.getByRole('button', { name: 'Düzeltme iste' }))
    expect(screen.getByText('Öğrenciye neyin düzeltileceğini yazın.')).toBeTruthy()
    expect(count(calls, 'POST /api/documents/5/review')).toBe(1)

    await fireEvent.changeText(screen.getByLabelText('Öğrenciye açıklama'), 'İmza eksik.')
    await fireEvent.press(screen.getByRole('button', { name: 'Düzeltme iste' }))
    await waitFor(() => expect(last(calls, 'POST /api/documents/5/review')?.body).toEqual({ status: 'CorrectionRequested', note: 'İmza eksik.' }))
  })
})

describe('görüşme notu formu', () => {
  it('validates, then sends a shared note with follow-up and the discussed alert', async () => {
    const today = todayIsoDate()
    const { app, calls } = await openAs('/danisman/ogrenciler/1', {
      ...studentDetailHandlers(),
      'POST /api/students/1/meeting-notes': () => ok(meetingNote({ id: 40 })),
    })

    await fireEvent.press(await screen.findByRole('button', { name: 'Not ekle' }))
    await waitFor(() => expect(app.getPathname()).toBe('/danisman/ogrenciler/1/not'))

    await fireEvent.changeText(await screen.findByLabelText('Görüşme tarihi'), '01.01.2099')
    await fireEvent.press(screen.getByRole('button', { name: 'Notu kaydet' }))
    expect(screen.getByText('Görüşme tarihi ileri bir tarih olamaz.')).toBeTruthy()
    expect(screen.getByText('Görüşme özetini yazın.')).toBeTruthy()

    await fireEvent.changeText(screen.getByLabelText('Görüşme tarihi'), '31.02.2026')
    expect(screen.getByText('Tarihi GG.AA.YYYY biçiminde yazın (ör. 14.10.2026).')).toBeTruthy()

    await fireEvent.press(screen.getByRole('button', { name: 'Görüşme tarihi: Bugün' }))
    await fireEvent.press(screen.getByRole('radio', { name: 'Online' }))
    await fireEvent.changeText(screen.getByLabelText('Görüşme özeti'), ' Ders planı konuşuldu. ')
    await fireEvent.press(await screen.findByRole('checkbox', { name: 'GANO 2.00 altına düştü — GANO 1.95' }))
    await fireEvent.press(screen.getByRole('checkbox', { name: 'Öğrenciyle paylaş' }))
    await fireEvent.press(screen.getByRole('checkbox', { name: 'Takip gerekiyor' }))
    await fireEvent.press(screen.getByRole('button', { name: 'Sonraki görüşme tarihi (isteğe bağlı): 1 hafta sonra' }))

    // 8.1: takip işaretlenince neden zorunlu
    await fireEvent.press(screen.getByRole('button', { name: 'Notu kaydet' }))
    expect(screen.getByText('Takip nedenini yazın.')).toBeTruthy()
    expect(count(calls, 'POST /api/students/1/meeting-notes')).toBe(0)
    await fireEvent.changeText(screen.getByLabelText('Takip nedeni'), '  Ders yükü fazla  ')
    await fireEvent.press(screen.getByRole('button', { name: 'Notu kaydet' }))

    await waitFor(() => expect(count(calls, 'POST /api/students/1/meeting-notes')).toBe(1))
    const week = new Date(`${today}T00:00:00Z`)
    week.setUTCDate(week.getUTCDate() + 7)
    expect(last(calls, 'POST /api/students/1/meeting-notes')?.body).toEqual({
      meetingDate: today,
      meetingType: 'Online',
      topic: 'AcademicStatus',
      summary: 'Ders planı konuşuldu.',
      decision: null,
      nextStep: null,
      isSharedWithStudent: true,
      requiresFollowUp: true,
      followUpReason: 'Ders yükü fazla',
      nextMeetingDate: week.toISOString().slice(0, 10),
      discussedAlertIds: [21],
    })
    await waitFor(() => expect(app.getPathname()).toBe('/danisman/ogrenciler/1'))
  })

  it('edits an existing note with PUT, starting from its current values', async () => {
    const { calls } = await openAs('/danisman/ogrenciler/1', {
      ...studentDetailHandlers(),
      'PUT /api/meeting-notes/31': () => ok(meetingNote()),
    })

    await fireEvent.press(await screen.findByRole('button', { name: 'Düzenle: 18 Eki 2026 notu' }))
    expect(await screen.findByDisplayValue('18.10.2026')).toBeTruthy()
    expect(screen.getByDisplayValue('GANO 2.00 altına düştüğü için çalışma planı konuşuldu.')).toBeTruthy()
    await fireEvent.changeText(screen.getByLabelText('Sonraki adım (isteğe bağlı)'), 'Kasım sonunda tekrar görüşülecek.')
    await fireEvent.press(screen.getByRole('button', { name: 'Değişiklikleri kaydet' }))

    await waitFor(() => expect(count(calls, 'PUT /api/meeting-notes/31')).toBe(1))
    expect(last(calls, 'PUT /api/meeting-notes/31')?.body).toMatchObject({
      meetingDate: '2026-10-18',
      nextStep: 'Kasım sonunda tekrar görüşülecek.',
      isSharedWithStudent: true,
      requiresFollowUp: true,
      nextMeetingDate: '2026-11-18',
    })
  })

  it('opens prefilled from a completed appointment', async () => {
    await openAs('/danisman/ogrenciler/1/not?tarih=2026-11-18&tur=Online&konu=Career', studentDetailHandlers())

    expect(await screen.findByDisplayValue('18.11.2026')).toBeTruthy()
    expect(screen.getByRole('radio', { name: 'Online' })).toBeSelected()
    expect(screen.getByRole('radio', { name: 'Kariyer' })).toBeSelected()
  })

  it('requires topicTitle when topic is Other and sends it on submit', async () => {
    const { calls } = await openAs('/danisman/ogrenciler/1', {
      ...studentDetailHandlers(),
      'POST /api/students/1/meeting-notes': () => ok(meetingNote({ id: 41, topic: 'Other', topicTitle: 'Yatay geçiş durumu' })),
    })

    await fireEvent.press(await screen.findByRole('button', { name: 'Not ekle' }))
    await fireEvent.press(await screen.findByRole('radio', { name: 'Diğer' }))
    await fireEvent.changeText(screen.getByLabelText('Görüşme özeti'), 'Yatay geçiş konuşuldu.')
    await fireEvent.press(screen.getByRole('button', { name: 'Notu kaydet' }))

    expect(screen.getByText('"Diğer" konusu için kısa bir konu başlığı yazın.')).toBeTruthy()
    expect(count(calls, 'POST /api/students/1/meeting-notes')).toBe(0)

    await fireEvent.changeText(screen.getByLabelText('Konu başlığı'), '  Yatay geçiş durumu  ')
    await fireEvent.press(screen.getByRole('button', { name: 'Notu kaydet' }))

    await waitFor(() => expect(count(calls, 'POST /api/students/1/meeting-notes')).toBe(1))
    expect(last(calls, 'POST /api/students/1/meeting-notes')?.body).toMatchObject({
      topic: 'Other',
      topicTitle: 'Yatay geçiş durumu',
    })
  })
})

describe('randevular', () => {
  const byView = (calls: RecordedCall[], items: Record<string, ReturnType<typeof appointment>[]>) => () => {
    const view = /view=(\w+)/.exec(last(calls, 'GET /api/appointments')?.search ?? '')?.[1] ?? 'Pending'
    return ok(page(items[view] ?? []))
  }

  it('lists the chosen view; buttons follow the server flags; cancelling needs a note, rejecting does not', async () => {
    const pending = appointment({ id: 1, canApprove: true, canPropose: true, canReject: true, canCancel: false })
    const upcoming = appointment({ id: 2, status: 'Approved', effectiveStatus: 'Approved', date: '2026-11-26', canCancel: true })
    // Yanıt, son isteğin view parametresine göre seçilir (çağrı kaydı açıldıktan sonra bağlanır)
    const holder: { calls: RecordedCall[] } = { calls: [] }
    const opened = await openAs('/danisman/randevular', {
      'GET /api/appointments': () => byView(holder.calls, { Pending: [pending], Upcoming: [upcoming] })(),
      'POST /api/appointments/1/reject': () => ok(pending),
      'POST /api/appointments/2/cancel': () => ok(upcoming),
    })
    holder.calls = opened.calls
    const recorded = opened.calls

    expect(await screen.findByRole('button', { name: 'Onayla: Mehmet Yılmaz, 25 Kas 2026, 14:00' })).toBeTruthy()
    expect(last(recorded, 'GET /api/appointments')?.search).toContain('view=Pending')
    expect(screen.queryByRole('button', { name: /^İptal et/ })).toBeNull()

    await fireEvent.press(screen.getByRole('button', { name: 'Reddet: Mehmet Yılmaz, 25 Kas 2026, 14:00' }))
    await fireEvent.press(screen.getByRole('button', { name: 'Reddet' }))
    await waitFor(() => expect(last(recorded, 'POST /api/appointments/1/reject')?.body).toEqual({ note: null }))

    await fireEvent.press(screen.getByRole('radio', { name: 'Yaklaşan' }))
    await fireEvent.press(await screen.findByRole('button', { name: 'İptal et: Mehmet Yılmaz, 26 Kas 2026, 14:00' }))
    await fireEvent.press(screen.getByRole('button', { name: 'İptal et' }))
    expect(screen.getByText('Öğrenciye bir açıklama yazın.')).toBeTruthy()
    expect(count(recorded, 'POST /api/appointments/2/cancel')).toBe(0)
    await fireEvent.changeText(screen.getByLabelText('Öğrenciye açıklama'), 'Toplantım çıktı.')
    await fireEvent.press(screen.getByRole('button', { name: 'İptal et' }))
    await waitFor(() => expect(last(recorded, 'POST /api/appointments/2/cancel')?.body).toEqual({ note: 'Toplantım çıktı.' }))
  })

  it('marks an appointment completed and offers the prefilled note form', async () => {
    const outcome = appointment({ id: 3, studentId: 1, status: 'Approved', effectiveStatus: 'AwaitingOutcome', date: '2026-11-18', meetingType: 'Online', topic: 'Career', canCancel: false, canMarkOutcome: true })
    const holder: { calls: RecordedCall[] } = { calls: [] }
    const opened = await openAs('/danisman/randevular', {
      ...studentDetailHandlers(),
      'GET /api/appointments': () => byView(holder.calls, { Outcome: [outcome] })(),
      'POST /api/appointments/3/complete': () => ok({ ...outcome, status: 'Completed', effectiveStatus: 'Completed' }),
    })
    holder.calls = opened.calls

    await fireEvent.press(await screen.findByRole('radio', { name: 'Sonuç bekleyen' }))
    await fireEvent.press(await screen.findByRole('button', { name: 'Tamamlandı: Mehmet Yılmaz, 18 Kas 2026, 14:00' }))
    expect(await screen.findByText('Mehmet Yılmaz ile görüşme tamamlandı olarak işaretlendi. Görüşme notunu şimdi yazabilirsiniz.')).toBeTruthy()

    await fireEvent.press(screen.getByRole('button', { name: 'Görüşme notu yaz' }))
    await waitFor(() => expect(opened.app.getPathname()).toBe('/danisman/ogrenciler/1/not'))
    expect(await screen.findByDisplayValue('18.11.2026')).toBeTruthy()
    expect(screen.getByRole('radio', { name: 'Kariyer' })).toBeSelected()
  })
})

describe('belge kategorileri (8.6)', () => {
  const category = {
    id: 12,
    name: 'Staj defteri',
    description: null,
    opensOn: '2026-12-01',
    closesOn: '2026-12-31',
    closedAt: null,
    state: 'Open' as const,
    studentCount: 20,
    submittedCount: 12,
    pendingCount: 3,
    documentCount: 14,
    canEdit: true,
    canClose: true,
    canDelete: false,
  }
  const options = [
    { id: 1, studentNumber: '220201034', firstName: 'Mehmet', lastName: 'Yılmaz', classYear: 3 },
    { id: 2, studentNumber: '230201012', firstName: 'Elif', lastName: 'Aydın', classYear: 2 },
  ]

  it('filters documents by category and opens category management', async () => {
    const { app, calls } = await openAs('/danisman/belgeler', {
      'GET /api/documents': () => ok(documentList([])),
      'GET /api/document-categories': () => ok([category]),
      'GET /api/document-categories/12': () =>
        ok({
          category,
          students: [
            { studentId: 2, studentNumber: '230201012', firstName: 'Elif', lastName: 'Aydın', classYear: 2, status: 'NotSubmitted', lastUploadedAt: null, isActiveAdvisee: true },
          ],
        }),
    })

    await fireEvent.press(await screen.findByRole('radio', { name: 'Staj defteri' }))
    await waitFor(() => expect(last(calls, 'GET /api/documents')?.search).toContain('categoryId=12'))
    expect(last(calls, 'GET /api/documents')?.search).toContain('scope=Current')

    await fireEvent.press(screen.getByRole('button', { name: 'Belge kategorileri' }))
    await waitFor(() => expect(app.getPathname()).toBe('/danisman/kategoriler'))
    expect(await screen.findByText('1 Ara 2026 – 31 Ara 2026 · 12/20 öğrenci yükledi · 3 belge incelenmeyi bekliyor')).toBeTruthy()
    expect(screen.getByText('Açık')).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Staj defteri: sil' })).toBeNull()

    await fireEvent.press(screen.getByRole('button', { name: 'Staj defteri: kim yükledi' }))
    expect(await screen.findByText('Elif Aydın')).toBeTruthy()
    expect(screen.getByText('Yüklemedi')).toBeTruthy()
  })

  it('opens a category for selected students', async () => {
    let body: unknown
    const { app } = await openAs('/danisman/kategoriler', {
      'GET /api/document-categories/student-options': () => ok(options),
      'POST /api/document-categories': (request) => {
        body = request.body
        return { status: 201, body: { category, students: [] } }
      },
    })

    await fireEvent.press(await screen.findByRole('button', { name: 'Yeni kategori' }))
    await waitFor(() => expect(app.getPathname()).toBe('/danisman/kategoriler/form'))
    await screen.findByRole('checkbox', { name: /Mehmet Yılmaz/ })

    // Ad ve öğrenci zorunlu
    await fireEvent.press(screen.getByRole('button', { name: 'Kategoriyi aç' }))
    expect(await screen.findByText('Kategorinin adını yazın.')).toBeTruthy()
    expect(screen.getByText('Kategorinin açılacağı en az bir öğrenci seçin.')).toBeTruthy()

    await fireEvent.changeText(screen.getByLabelText('Kategori adı'), ' Staj defteri ')
    await fireEvent.changeText(screen.getByLabelText('Açılış günü'), '01.12.2026')
    await fireEvent.changeText(screen.getByLabelText('Son gün'), '31.12.2026')
    await fireEvent.press(screen.getByRole('radio', { name: '2. sınıf' }))
    expect(screen.queryByRole('checkbox', { name: /Mehmet Yılmaz/ })).toBeNull()
    await fireEvent.press(screen.getByRole('button', { name: 'Görünenleri seç' }))
    expect(screen.getByText('Öğrenciler · 1 seçildi')).toBeTruthy()
    await fireEvent.press(screen.getByRole('button', { name: 'Kategoriyi aç' }))

    await waitFor(() =>
      expect(body).toEqual({ name: 'Staj defteri', description: null, opensOn: '2026-12-01', closesOn: '2026-12-31', studentIds: [2] }),
    )
    await waitFor(() => expect(app.getPathname()).toBe('/danisman/kategoriler'))
  })
})

describe('mail (8.7)', () => {
  const status = {
    enabled: true,
    maxRecipients: 500,
    subjectMaxLength: 150,
    bodyMaxLength: 5000,
    placeholders: [
      { key: 'ad', label: 'Öğrencinin adı' },
      { key: 'danisman', label: 'Danışmanın unvanı ve adı' },
    ],
  }
  const template = {
    key: 'builtin:gorusme', id: null, name: 'Görüşmeye çağrı', subject: 'Danışmanlık görüşmesi',
    body: 'Merhaba {ad},', builtIn: true, updatedAt: null,
  }
  const preview = {
    studentCount: 1, messageCount: 1, missingPersonalCount: 1, sampleStudentName: 'Mehmet Yılmaz',
    sampleSubject: 'Danışmanlık görüşmesi', sampleBody: 'Merhaba Mehmet, Dr. Öğr. Üyesi Ayşe Kaya',
  }
  const sentMail = {
    id: 3, kind: 'DeadlineReminder' as const, subject: 'Hatırlatma: "Staj defteri" için son gün 9 Ara 2026', body: 'Merhaba Mehmet,',
    toAddress: '220201034@ogr.ornek.edu.tr', addressSource: 'School' as const, status: 'Sent' as const, createdAt: '2026-12-07T06:00:00Z',
    sentAt: '2026-12-07T06:00:10Z', advisorName: 'Dr. Öğr. Üyesi Ayşe Kaya',
  }
  const recipients = (addresses: { address: string; source: 'School' | 'Personal' | 'Manual' }[]) => ({
    studentCount: 1, messageCount: addresses.length, missingPersonalCount: 0,
    items: [{ studentId: 1, studentNumber: '220201034', firstName: 'Mehmet', lastName: 'Yılmaz', addresses }],
  })
  const mailHandlers = {
    'GET /api/emails/status': () => ok(status),
    'GET /api/email-templates': () => ok([template]),
    'POST /api/emails/recipients': () => ok(recipients([{ address: '220201034@ogr.ornek.edu.tr', source: 'School' }])),
  }

  it('lists the mails sent to the student and opens the body', async () => {
    await openAs('/danisman/ogrenciler/1', { ...studentDetailHandlers(), 'GET /api/students/1/emails': () => ok(page([sentMail])) })

    const entry = await screen.findByRole('button', { name: /^Hatırlatma: "Staj defteri" için son gün 9 Ara 2026, Gönderildi/ })
    expect(screen.getByText('Otomatik hatırlatma')).toBeTruthy()
    expect(screen.queryByText('Merhaba Mehmet,')).toBeNull()
    await fireEvent.press(entry)
    expect(screen.getByText('Merhaba Mehmet,')).toBeTruthy()
  })

  it('writes to this student from a template: validates, previews, then sends and goes back', async () => {
    const { app, calls } = await openAs('/danisman/ogrenciler/1', {
      ...studentDetailHandlers(),
      ...mailHandlers,
      'POST /api/emails/preview': () => ok(preview),
      'POST /api/emails': () => ({ status: 201, body: {} }),
    })

    await fireEvent.press(await screen.findByRole('button', { name: 'Mail gönder' }))
    await waitFor(() => expect(app.getPathname()).toBe('/danisman/ogrenciler/1/mail'))
    await fireEvent.press(await screen.findByRole('button', { name: 'Önizle' }))
    expect(screen.getByText('Mailin konusunu yazın.')).toBeTruthy()
    expect(screen.getByText('Mailin metnini yazın.')).toBeTruthy()
    expect(count(calls, 'POST /api/emails/preview')).toBe(0)

    await fireEvent.press(screen.getByRole('radio', { name: 'Görüşmeye çağrı' }))
    expect(screen.getByLabelText('Konu').props.value).toBe('Danışmanlık görüşmesi')
    await fireEvent.press(screen.getByRole('button', { name: 'Danışmanın unvanı ve adı alanını ekle' }))
    expect(screen.getByLabelText('Metin').props.value).toBe('Merhaba {ad}, {danisman}')
    await fireEvent.press(screen.getByRole('radio', { name: 'Kişisel mail' }))
    await fireEvent.press(screen.getByRole('button', { name: 'Önizle' }))

    expect(await screen.findByText('Merhaba Mehmet, Dr. Öğr. Üyesi Ayşe Kaya')).toBeTruthy()
    expect(screen.getByText(/kişisel mail adresi yok; okul mailine gidecek/)).toBeTruthy()
    expect(last(calls, 'POST /api/emails/preview')?.body).toEqual({
      studentIds: [1], subject: 'Danışmanlık görüşmesi', body: 'Merhaba {ad}, {danisman}', addressChoice: 'Personal', templateKey: 'builtin:gorusme',
      manualAddress: null,
    })

    await fireEvent.press(screen.getByRole('button', { name: 'Gönder' }))
    await waitFor(() => expect(app.getPathname()).toBe('/danisman/ogrenciler/1'))
    expect(count(calls, 'POST /api/emails')).toBe(1)
  })

  it('shows the address for the choice and sends to an address typed by the advisor (8.8)', async () => {
    const { calls } = await openAs('/danisman/ogrenciler/1/mail', {
      ...studentDetailHandlers(),
      ...mailHandlers,
      'POST /api/emails/recipients': (request: { body: unknown }) =>
        ok((request.body as { addressChoice: string }).addressChoice === 'Both'
          ? recipients([{ address: '220201034@ogr.ornek.edu.tr', source: 'School' }, { address: 'mehmet@example.com', source: 'Personal' }])
          : recipients([{ address: '220201034@ogr.ornek.edu.tr', source: 'School' }])),
      'POST /api/emails/preview': () => ok({ ...preview, missingPersonalCount: 0 }),
    })

    expect(await screen.findByText('220201034@ogr.ornek.edu.tr')).toBeTruthy()
    await fireEvent.press(screen.getByRole('radio', { name: 'İkisi' }))
    expect(await screen.findByText('mehmet@example.com')).toBeTruthy()
    expect(screen.getByText('Kişisel')).toBeTruthy()

    await fireEvent.press(screen.getByRole('button', { name: 'Adresi elle gir' }))
    expect(screen.getByLabelText('Mail adresi').props.value).toBe('220201034@ogr.ornek.edu.tr')
    await fireEvent.changeText(screen.getByLabelText('Mail adresi'), 'ben@gmail')
    await fireEvent.changeText(screen.getByLabelText('Konu'), 'Görüşme')
    await fireEvent.changeText(screen.getByLabelText('Metin'), 'Merhaba')
    await fireEvent.press(screen.getByRole('button', { name: 'Önizle' }))
    expect(screen.getByText('Geçerli bir mail adresi yazın (ör. ad@ornek.com).')).toBeTruthy()
    expect(count(calls, 'POST /api/emails/preview')).toBe(0)

    await fireEvent.changeText(screen.getByLabelText('Mail adresi'), 'ben@gmail.com')
    await fireEvent.press(screen.getByRole('button', { name: 'Önizle' }))
    expect(await screen.findByText('Mail yalnızca elle girdiğiniz ben@gmail.com adresine gidecek.')).toBeTruthy()
    expect(last(calls, 'POST /api/emails/preview')?.body).toMatchObject({ studentIds: [1], manualAddress: 'ben@gmail.com' })
  })

  it('keeps sending disabled while mail is turned off', async () => {
    await openAs('/danisman/ogrenciler/1/mail', {
      ...studentDetailHandlers(),
      ...mailHandlers,
      'GET /api/emails/status': () => ok({ ...status, enabled: false }),
      'POST /api/emails/preview': () => ok({ ...preview, missingPersonalCount: 0 }),
    })

    expect(await screen.findByText(/Mail gönderimi şu anda kapalı/)).toBeTruthy()
    await fireEvent.changeText(screen.getByLabelText('Konu'), 'Duyuru')
    await fireEvent.changeText(screen.getByLabelText('Metin'), 'Merhaba')
    await fireEvent.press(screen.getByRole('button', { name: 'Önizle' }))
    const send = await screen.findByRole('button', { name: 'Gönder' })
    expect(send.props.accessibilityState?.disabled).toBe(true)
  })
})

describe('danışman bildirimleri', () => {
  it('opens the documents screen from a "document uploaded" notification', async () => {
    const { app, calls } = await openAs('/danisman/bildirimler', {
      'GET /api/notifications': () => ok(notificationList([notification({ id: 7, type: 'DocumentUploaded', title: 'Yeni belge', link: '/belgeler' })])),
      'POST /api/notifications/7/read': () => ({ status: 204 }),
      'GET /api/documents': () => ok(documentList([documentItem({ canReview: true })])),
    })

    await fireEvent.press(await screen.findByText('Yeni belge'))

    await waitFor(() => expect(app.getPathname()).toBe('/danisman/belgeler'))
    expect(count(calls, 'POST /api/notifications/7/read')).toBe(1)
    expect(await screen.findByRole('button', { name: 'İncelendi: staj-kabul.pdf' })).toBeTruthy()
    expect(calls.find((c) => c.key === 'GET /api/documents')?.search).toContain('view=Pending')
  })
})
