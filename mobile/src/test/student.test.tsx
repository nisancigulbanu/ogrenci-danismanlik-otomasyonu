import * as DocumentPicker from 'expo-document-picker'
import { File } from 'expo-file-system'
import { router } from 'expo-router'
import { act, fireEvent, renderRouter, screen, waitFor, within } from 'expo-router/testing-library'
import * as Sharing from 'expo-sharing'
import { StyleSheet } from 'react-native'
import { colors } from '../theme'
import {
  appointment,
  dashboard,
  documentItem,
  documentList,
  notification,
  notificationList,
  page,
  slots,
  studentHomeHandlers,
} from './fixtures'
import { formFields, mockFetch, mockUpload, ok, resetMobileState, session, type MockResult } from './utils'

type Handlers = Record<string, (request: { body: unknown }) => MockResult>

/** Kayıtlı öğrenci oturumuyla verilen adresi açar. */
async function openAs(url: string, handlers: Handlers = {}) {
  resetMobileState('R0')
  const calls = mockFetch({ ...studentHomeHandlers, 'POST /api/auth/refresh': () => ok(session()), ...handlers })
  const app = await renderRouter('./src/app', { initialUrl: url })
  return { app, calls }
}

const count = (calls: { key: string }[], key: string) => calls.filter((c) => c.key === key).length
const colorOf = (element: { props: { style?: unknown } }) => (StyleSheet.flatten(element.props.style as object) as { color?: string } | undefined)?.color

describe('ana sayfa', () => {
  it('shows advisor, next appointment and academic summary totals with a neutral GPA', async () => {
    await openAs('/ogrenci')

    expect(await screen.findByText('Hoş geldiniz, Mehmet')).toBeTruthy()
    expect(screen.getByText('Sıradaki randevunuz Çarşamba 25 Kasım, 14:00')).toBeTruthy()
    expect(screen.getByText('Dr. Öğr. Üyesi Ayşe Kaya')).toBeTruthy()
    expect(screen.getByText('Ders seçimi · Yüz yüze')).toBeTruthy()

    // GANO 1.95 eşiğin altında olsa da öğrenciye nötr gösterilir (K-34): turuncu değil
    const gpa = screen.getByText('1.95')
    expect(colorOf(gpa)).not.toBe(colors.warning)
    expect(screen.getByLabelText('Bu dönem (2026-2027 Güz): 30 AKTS')).toBeTruthy()
    // Ders listesi, notlar ve devamsızlık kapsam dışıdır (5.9)
    expect(screen.queryByText(/Devamsızlık|aldığınız dersler|zorunlu ders/)).toBeNull()
  })

  it('accepts a proposed time from the home screen and reloads the dashboard', async () => {
    const proposal = { id: 9, date: '2026-11-26', startTime: '10:00:00', meetingType: 'Online' as const, topic: 'Career' as const, topicTitle: null }
    const { calls } = await openAs('/ogrenci', {
      'GET /api/student/dashboard': () => ok(dashboard({ proposals: [proposal], proposedCount: 1 })),
      'POST /api/appointments/9/accept': () => ok(appointment({ id: 9, status: 'Approved', effectiveStatus: 'Approved' })),
    })

    expect(await screen.findByText('Önerilen saat: Perşembe 26 Kasım, 10:00')).toBeTruthy()
    await fireEvent.press(screen.getByRole('button', { name: 'Kabul et: Perşembe 26 Kasım, 10:00' }))

    await waitFor(() => expect(count(calls, 'GET /api/student/dashboard')).toBe(2))
    expect(count(calls, 'POST /api/appointments/9/accept')).toBe(1)
  })

  it('opens the request form from home with the list underneath (back returns to the list)', async () => {
    const { app } = await openAs('/ogrenci', {
      'GET /api/appointment-slots': () => ok(slots()),
      'GET /api/appointments': () => ok(page([])),
    })

    await fireEvent.press(await screen.findByRole('button', { name: 'Randevu talep et' }))
    await waitFor(() => expect(app.getPathname()).toBe('/ogrenci/randevular/yeni'))
    await act(async () => router.back())

    await waitFor(() => expect(app.getPathname()).toBe('/ogrenci/randevular'))
    expect(await screen.findByText('Henüz randevu talebiniz yok.')).toBeTruthy()
  })

  it('explains when no advisor is assigned and shows server errors', async () => {
    await openAs('/ogrenci', { 'GET /api/student/dashboard': () => ok(dashboard({ advisor: null })) })
    expect(await screen.findByText('Henüz atanmış bir danışmanınız yok. Danışmanınız atandığında bilgileri burada görünür.')).toBeTruthy()

    await openAs('/ogrenci', { 'GET /api/student/dashboard': () => ({ status: 403, body: { detail: 'Bu sayfa yalnızca öğrenciler içindir.' } }) })
    expect(await screen.findByText('Bu sayfa yalnızca öğrenciler içindir.')).toBeTruthy()
  })

  it('opens all shared notes from the student-only endpoint, page by page', async () => {
    const note = (id: number) => ({
      id,
      meetingDate: '2026-11-10',
      meetingType: 'InPerson' as const,
      topic: 'AcademicStatus' as const,
      summary: `Görüşme ${id}`,
      decision: null,
      nextStep: null,
      advisorName: 'Dr. Öğr. Üyesi Ayşe Kaya',
    })
    const { app, calls } = await openAs('/ogrenci', {
      'GET /api/student/dashboard': () => ok(dashboard({ sharedNotes: [note(1)], sharedNoteCount: 12 })),
      'GET /api/student/meeting-notes': () => {
        const second = calls.filter((c) => c.key === 'GET /api/student/meeting-notes').at(-1)?.search.includes('page=2')
        return ok(second ? page([note(11), note(12)], {}, 2, 10, 12) : page(Array.from({ length: 10 }, (_, i) => note(i + 1)), {}, 1, 10, 12))
      },
    })

    await fireEvent.press(await screen.findByRole('button', { name: 'Tüm notlar (12)' }))
    await waitFor(() => expect(app.getPathname()).toBe('/ogrenci/notlar'))
    expect(await screen.findByText('Görüşme 10')).toBeTruthy()

    await fireEvent.press(screen.getByRole('button', { name: 'Daha fazla göster (2)' }))
    expect(await screen.findByText('Görüşme 12')).toBeTruthy()
    expect(calls.some((c) => c.key.startsWith('GET /api/students/'))).toBe(false)
  })
})

describe('randevular', () => {
  it('lists requests with text badges; buttons follow the server flags', async () => {
    const { calls } = await openAs('/ogrenci/randevular', {
      'GET /api/appointments': () =>
        ok(
          page([
            appointment({ id: 1 }),
            appointment({
              id: 3,
              date: '2026-11-27',
              status: 'Cancelled',
              effectiveStatus: 'Cancelled',
              cancelledByRole: 'Student',
              responseNote: 'Sınavım var.',
              canCancel: false,
            }),
            appointment({
              id: 2,
              status: 'Proposed',
              effectiveStatus: 'Proposed',
              timeChanged: true,
              date: '2026-11-26',
              startTime: '11:00:00',
              responseNote: 'O saatte dersim var.',
              canAccept: true,
              canCancel: false,
            }),
          ]),
        ),
      'POST /api/appointments/2/accept': () => ok(appointment({ id: 2 })),
    })

    expect(await screen.findByText('Onay bekliyor')).toBeTruthy()
    expect(screen.getByText('Saat değişti → 26 Kas')).toBeTruthy()
    expect(screen.getByText('Danışman notu: O saatte dersim var.')).toBeTruthy()
    // Öğrencinin kendi iptal açıklaması danışman notu gibi gösterilmez
    expect(screen.getByText('Açıklamanız: Sınavım var.')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'İptal et: 25 Kas 2026, 14:00' })).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'İptal et: 26 Kas 2026, 11:00' })).toBeNull()
    expect(screen.queryByRole('button', { name: 'Kabul et: 25 Kas 2026, 14:00' })).toBeNull()

    await fireEvent.press(screen.getByRole('button', { name: 'Kabul et: 26 Kas 2026, 11:00' }))
    await waitFor(() => expect(count(calls, 'POST /api/appointments/2/accept')).toBe(1))
    expect(calls.find((c) => c.key === 'GET /api/appointments')?.search).toContain('view=All')
  })

  it('cancels with an optional note for the advisor', async () => {
    const { calls } = await openAs('/ogrenci/randevular', {
      'GET /api/appointments': () => ok(page([appointment({ id: 1 })])),
      'POST /api/appointments/1/cancel': () => ok(appointment({ id: 1, status: 'Cancelled', effectiveStatus: 'Cancelled' })),
    })

    await fireEvent.press(await screen.findByRole('button', { name: 'İptal et: 25 Kas 2026, 14:00' }))
    expect(screen.getByText('25 Kas 2026, 14:00 tarihli talebiniz iptal edilecek.')).toBeTruthy()
    await fireEvent.changeText(screen.getByLabelText('Danışmanınıza açıklama (isteğe bağlı)'), '  Sınavım var  ')
    await fireEvent.press(screen.getByRole('button', { name: 'İptal et' }))

    await waitFor(() => expect(calls.find((c) => c.key === 'POST /api/appointments/1/cancel')?.body).toEqual({ note: 'Sınavım var' }))
  })

  it('requires a slot, then sends the request and returns to the list', async () => {
    const { app, calls } = await openAs('/ogrenci/randevular/yeni', {
      'GET /api/appointment-slots': () => ok(slots()),
      'POST /api/appointments': () => ok(appointment()),
      'GET /api/appointments': () => ok(page([appointment()])),
    })

    await fireEvent.press(await screen.findByRole('button', { name: 'Talebi gönder' }))
    expect(screen.getByText('Önce bir saat seçin.')).toBeTruthy()
    expect(count(calls, 'POST /api/appointments')).toBe(0)

    // İlk gün (pazartesi) açılır; dolu dilim seçilemez
    expect(screen.getByRole('button', { name: '10:00, dolu' })).toBeDisabled()
    await fireEvent.press(screen.getByRole('tab', { name: 'Çarşamba 25 Kasım, 1 müsait saat' }))
    await fireEvent.press(screen.getByRole('button', { name: '14:00, müsait' }))
    expect(screen.getByText('Çarşamba 25 Kasım, 14:00–14:20')).toBeTruthy()
    await fireEvent.press(screen.getByRole('radio', { name: 'Online' }))
    await fireEvent.press(screen.getByRole('radio', { name: 'Staj' }))
    await fireEvent.press(screen.getByRole('button', { name: 'Talebi gönder' }))

    await waitFor(() => expect(app.getPathname()).toBe('/ogrenci/randevular'))
    expect(calls.find((c) => c.key === 'POST /api/appointments')?.body).toEqual({
      date: '2026-11-25',
      startTime: '14:00:00',
      meetingType: 'Online',
      topic: 'Internship',
      topicTitle: null,
      description: null,
    })
    expect(await screen.findByText('Talebiniz danışmanınıza iletildi. Yanıtlanınca bildirim alırsınız.')).toBeTruthy()
  })

  it('asks for a required title when the topic is "Diğer" (8.1)', async () => {
    const { calls } = await openAs('/ogrenci/randevular/yeni', {
      'GET /api/appointment-slots': () => ok(slots()),
      'POST /api/appointments': () => ok(appointment()),
      'GET /api/appointments': () => ok(page([appointment()])),
    })

    await fireEvent.press(await screen.findByRole('tab', { name: 'Çarşamba 25 Kasım, 1 müsait saat' }))
    await fireEvent.press(screen.getByRole('button', { name: '14:00, müsait' }))
    expect(screen.queryByLabelText('Konu başlığı')).toBeNull()
    await fireEvent.press(screen.getByRole('radio', { name: 'Diğer' }))

    await fireEvent.press(screen.getByRole('button', { name: 'Talebi gönder' }))
    expect(screen.getByText('Konu başlığını yazın.')).toBeTruthy()
    expect(count(calls, 'POST /api/appointments')).toBe(0)

    await fireEvent.changeText(screen.getByLabelText('Konu başlığı'), '  Çift anadal başvurusu ')
    expect(screen.queryByText('Konu başlığını yazın.')).toBeNull()
    await fireEvent.press(screen.getByRole('button', { name: 'Talebi gönder' }))

    await waitFor(() => expect(count(calls, 'POST /api/appointments')).toBe(1))
    expect(calls.find((c) => c.key === 'POST /api/appointments')?.body).toMatchObject({ topic: 'Other', topicTitle: 'Çift anadal başvurusu' })
  })

  it('blocks new requests at the open-request limit', async () => {
    await openAs('/ogrenci/randevular/yeni', { 'GET /api/appointment-slots': () => ok(slots({ canRequest: false, openRequestCount: 3 })) })

    expect(await screen.findByText(/Aynı anda en fazla 3 açık talebiniz olabilir/)).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Talebi gönder' })).toBeDisabled()
  })
})

describe('belgeler', () => {
  const pick = DocumentPicker.getDocumentAsync as jest.Mock
  const pickFile = (name: string, size: number, mimeType = 'application/pdf') =>
    pick.mockResolvedValueOnce({ canceled: false, assets: [{ uri: `file:///cache/${name}`, name, size, mimeType }] })

  it('lists documents; open downloads with the token and shows the share sheet', async () => {
    const download = File.downloadFileAsync as unknown as jest.Mock
    download.mockClear()
    await openAs('/ogrenci/belgeler', {
      'GET /api/documents': () =>
        ok(
          documentList([
            documentItem(),
            documentItem({
              id: 6,
              fileName: 'dilekce.pdf',
              type: 'Petition',
              status: 'CorrectionRequested',
              effectiveStatus: 'CorrectionRequested',
              reviewNote: 'İmza eksik.',
              canDelete: false,
              canReplace: true,
            }),
          ]),
        ),
    })

    expect(await screen.findByText('Bekliyor')).toBeTruthy()
    expect(screen.getByText('Düzeltme istendi')).toBeTruthy()
    expect(screen.getByText('Danışman notu: İmza eksik.')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Geri çek: staj-kabul.pdf' })).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Geri çek: dilekce.pdf' })).toBeNull()
    expect(screen.queryByRole('button', { name: 'Düzeltilmiş sürümü yükle: staj-kabul.pdf' })).toBeNull()

    await fireEvent.press(screen.getByRole('button', { name: 'Aç: staj-kabul.pdf' }))
    await waitFor(() => expect(Sharing.shareAsync).toHaveBeenCalledWith('file:///cache/belgeler/staj-kabul.pdf', expect.objectContaining({ mimeType: 'application/pdf' })))
    const [url, , options] = download.mock.calls.at(-1)
    expect(url).toBe('http://10.0.2.2:5249/api/documents/5/file')
    expect(options.headers.Authorization).toBe('Bearer access-1')
  })

  it('reloads the list when the tab is focused again (changes made meanwhile by the advisor)', async () => {
    let reviewed = false
    const { calls } = await openAs('/ogrenci/belgeler', {
      'GET /api/documents': () =>
        ok(documentList([reviewed ? documentItem({ status: 'Reviewed', effectiveStatus: 'Reviewed', canDelete: false }) : documentItem()])),
    })
    expect(await screen.findByText('Bekliyor')).toBeTruthy()

    reviewed = true
    await fireEvent.press(screen.getByRole('button', { name: 'Ana sayfa' }))
    expect(await screen.findByText('Hoş geldiniz, Mehmet')).toBeTruthy()
    await fireEvent.press(screen.getByRole('button', { name: 'Belgelerim' }))

    expect(await screen.findByText('İncelendi')).toBeTruthy()
    expect(count(calls, 'GET /api/documents')).toBe(2)
  })

  it('withdraws a pending document after confirmation', async () => {
    const { calls } = await openAs('/ogrenci/belgeler', {
      'GET /api/documents': () => ok(documentList([documentItem()])),
      'DELETE /api/documents/5': () => ({ status: 204 }),
    })

    await fireEvent.press(await screen.findByRole('button', { name: 'Geri çek: staj-kabul.pdf' }))
    expect(screen.getByText('"staj-kabul.pdf" danışmanınız incelemeden geri çekilecek ve dosya silinecek.')).toBeTruthy()
    await fireEvent.press(screen.getByRole('button', { name: 'Geri çek' }))

    await waitFor(() => expect(count(calls, 'DELETE /api/documents/5')).toBe(1))
    await waitFor(() => expect(count(calls, 'GET /api/documents')).toBe(2))
  })

  it('checks the file before uploading, requires a description for "Diğer" and sends the form', async () => {
    const uploads = mockUpload(() => ({ status: 201, body: documentItem({ id: 8 }) }))
    const { app, calls } = await openAs('/ogrenci/belgeler/yukle', { 'GET /api/documents': () => ok(documentList([])) })

    pickFile('buyuk.pdf', 11 * 1024 * 1024)
    await fireEvent.press(await screen.findByRole('button', { name: 'Dosya seç' }))
    expect(await screen.findByText('Dosya en fazla 10 MB olabilir.')).toBeTruthy()

    pickFile('program.exe', 1000, 'application/octet-stream')
    await fireEvent.press(screen.getByRole('button', { name: 'Dosya seç' }))
    expect(await screen.findByText('Yalnızca PDF, JPG veya PNG dosyası yüklenebilir.')).toBeTruthy()

    pickFile('sozlesme.pdf', 2000)
    await fireEvent.press(screen.getByRole('button', { name: 'Dosya seç' }))
    expect(await screen.findByText('sozlesme.pdf')).toBeTruthy()
    await fireEvent.press(screen.getByRole('radio', { name: 'Diğer' }))
    await fireEvent.press(screen.getByRole('button', { name: 'Danışmana gönder' }))
    expect(screen.getByText('"Diğer" için belgenin ne olduğunu yazın.')).toBeTruthy()
    expect(uploads).toHaveLength(0)

    await fireEvent.changeText(screen.getByLabelText('Açıklama'), 'Staj sözleşmesi')
    await fireEvent.press(screen.getByRole('button', { name: 'Danışmana gönder' }))

    await waitFor(() => expect(app.getPathname()).toBe('/ogrenci/belgeler'))
    expect(formFields(uploads[0].body)).toEqual({
      file: { uri: 'file:///cache/sozlesme.pdf', name: 'sozlesme.pdf', type: 'application/pdf' },
      type: 'Other',
      description: 'Staj sözleşmesi',
    })
    expect(await screen.findByText('Belgeniz danışmanınıza iletildi. Durumunu bu listeden izleyebilirsiniz.')).toBeTruthy()
    expect(count(calls, 'GET /api/documents')).toBeGreaterThan(0)
  })

  it('sends a corrected version linked to the original, with the document locked', async () => {
    const uploads = mockUpload(() => ({ status: 201, body: documentItem({ id: 9 }) }))
    await openAs('/ogrenci/belgeler', {
      'GET /api/documents': () =>
        ok(
          documentList([
            documentItem({
              id: 6,
              fileName: 'dilekce.pdf',
              type: 'Petition',
              status: 'CorrectionRequested',
              effectiveStatus: 'CorrectionRequested',
              reviewNote: 'İmza eksik.',
              canDelete: false,
              canReplace: true,
            }),
          ]),
        ),
    })

    await fireEvent.press(await screen.findByRole('button', { name: 'Düzeltilmiş sürümü yükle: dilekce.pdf' }))
    expect(await screen.findByText('"dilekce.pdf" belgesinin düzeltilmiş sürümünü gönderiyorsunuz. Danışman notu: İmza eksik.')).toBeTruthy()
    // Belge kilitli: yalnızca düzeltilen belge görünür, kategori listesi istenmez
    expect(screen.getByRole('radio', { name: 'Dilekçe' })).toBeSelected()
    expect(screen.getByRole('radio', { name: 'Dilekçe' })).toBeDisabled()
    expect(screen.queryByRole('radio', { name: 'Diğer' })).toBeNull()

    pickFile('dilekce-imzali.pdf', 3000)
    await fireEvent.press(screen.getByRole('button', { name: 'Dosya seç' }))
    await fireEvent.press(await screen.findByRole('button', { name: 'Danışmana gönder' }))

    await waitFor(() => expect(uploads).toHaveLength(1))
    expect(formFields(uploads[0].body)).toMatchObject({ type: 'Petition', replacesDocumentId: '6' })
  })
})

describe('istenen belgeler (8.6)', () => {
  const pick = DocumentPicker.getDocumentAsync as jest.Mock
  const category = {
    id: 12,
    name: 'Staj defteri',
    description: 'Kurum onay sayfasıyla',
    opensOn: '2026-11-01',
    closesOn: '2026-12-31',
    state: 'Open' as const,
    status: 'NotSubmitted' as const,
    canUpload: true,
  }

  it('lists requested documents and uploads to the chosen category', async () => {
    const uploads = mockUpload(() => ({ status: 201, body: documentItem({ id: 8 }) }))
    const { app, calls } = await openAs('/ogrenci/belgeler', {
      'GET /api/documents': () => ok(documentList([])),
      'GET /api/student/document-categories': () =>
        ok([
          category,
          { ...category, id: 14, name: 'Transkript', description: null, opensOn: '2027-01-05', closesOn: '2027-01-20', state: 'Upcoming', canUpload: false },
        ]),
    })

    expect(await screen.findByText('Danışmanınızın istediği belgeler')).toBeTruthy()
    expect(screen.getByText('Son gün: 31 Ara 2026 · Kurum onay sayfasıyla')).toBeTruthy()
    expect(screen.getAllByText('Yüklemedi')).toHaveLength(2)
    expect(screen.getByText('Yükleme 5 Oca 2027 tarihinde açılacak · son gün 20 Oca 2027')).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Transkript belgesini yükle' })).toBeNull()
    // Mobilde liste bu dönemin belgeleridir (arşiv web'de)
    expect(calls.find((c) => c.key === 'GET /api/documents')?.search).toContain('scope=Current')

    await fireEvent.press(screen.getByRole('button', { name: 'Staj defteri belgesini yükle' }))
    await waitFor(() => expect(app.getPathname()).toBe('/ogrenci/belgeler/yukle'))
    expect(await screen.findByRole('radio', { name: 'Staj defteri (son gün 31 Ara 2026)' })).toBeSelected()
    expect(screen.queryByRole('radio', { name: /Transkript/ })).toBeNull()

    pick.mockResolvedValueOnce({ canceled: false, assets: [{ uri: 'file:///cache/defter.pdf', name: 'defter.pdf', size: 2000, mimeType: 'application/pdf' }] })
    await fireEvent.press(screen.getByRole('button', { name: 'Dosya seç' }))
    await screen.findByText('defter.pdf')
    // Kategoride açıklama isteğe bağlı
    await fireEvent.press(screen.getByRole('button', { name: 'Danışmana gönder' }))

    await waitFor(() => expect(uploads).toHaveLength(1))
    expect(formFields(uploads[0].body)).toMatchObject({ type: 'Other', categoryId: '12' })
  })
})

describe('bildirimler', () => {
  it('marks a tapped notification as read and opens the matching screen', async () => {
    const { app, calls } = await openAs('/ogrenci/bildirimler', {
      'GET /api/notifications': () => ok(notificationList([notification({ id: 3 })])),
      'POST /api/notifications/3/read': () => ({ status: 204 }),
      'GET /api/appointments': () => ok(page([])),
    })

    await fireEvent.press(await screen.findByText('Danışmanınız başka saat önerdi'))

    await waitFor(() => expect(app.getPathname()).toBe('/ogrenci/randevular'))
    expect(count(calls, 'POST /api/notifications/3/read')).toBe(1)
  })

  it('stays on the list for links without a mobile screen; marks all as read', async () => {
    const { app, calls } = await openAs('/ogrenci/bildirimler', {
      'GET /api/notifications': () => ok(notificationList([notification({ id: 4, link: '/ogrencilerim', title: 'Başka bir şey' })])),
      'POST /api/notifications/4/read': () => ({ status: 204 }),
      'POST /api/notifications/read-all': () => ({ status: 204 }),
    })

    await fireEvent.press(await screen.findByText('Başka bir şey'))
    await waitFor(() => expect(count(calls, 'POST /api/notifications/4/read')).toBe(1))
    expect(app.getPathname()).toBe('/ogrenci/bildirimler')

    await fireEvent.press(screen.getByRole('button', { name: 'Tümünü okundu işaretle' }))
    await waitFor(() => expect(count(calls, 'POST /api/notifications/read-all')).toBe(1))
  })

  it('refreshes the tab count when the list loads new notifications', async () => {
    // Liste yeni bildirimi getirirken sekme rozeti 60 sn'lik döngüyü beklememeli
    let summaryCalls = 0
    await openAs('/ogrenci/bildirimler', {
      'GET /api/notifications/summary': () =>
        ok({ unreadCount: ++summaryCalls === 1 ? 1 : 2, pendingAppointmentCount: 0, pendingDocumentCount: 0 }),
      'GET /api/notifications': () => ok(notificationList([notification({ id: 1 }), notification({ id: 2 })])),
    })

    expect(await screen.findByLabelText('Bildirimler, 2 okunmamış')).toBeTruthy()
  })

  it('shows the unread count on the tab, capped at 9+', async () => {
    await openAs('/ogrenci', {
      'GET /api/notifications/summary': () => ok({ unreadCount: 12, pendingAppointmentCount: 0, pendingDocumentCount: 0 }),
    })

    expect(await screen.findByText('9+')).toBeTruthy()
    const tab = screen.getByLabelText('Bildirimler, 9+ okunmamış')
    expect(within(tab).getByText('Bildirimler')).toBeTruthy()
  })
})

describe('danışmana mail (8.8)', () => {
  const info = {
    enabled: true,
    advisorName: 'Dr. Öğr. Üyesi Ayşe Kaya',
    dailyLimit: 5,
    sentLast24Hours: 1,
    subjectMaxLength: 150,
    bodyMaxLength: 5000,
    items: [
      {
        id: 9, subject: 'Ders kaydı', body: 'Hocam merhaba', advisorName: 'Dr. Öğr. Üyesi Ayşe Kaya', status: 'Sent' as const,
        createdAt: '2026-11-20T09:00:00Z', sentAt: '2026-11-20T09:00:10Z',
      },
    ],
  }

  it('opens from the home screen, checks the fields and sends to the advisor', async () => {
    const { app, calls } = await openAs('/ogrenci', {
      'GET /api/emails/to-advisor': () => ok(info),
      'POST /api/emails/to-advisor': () => ({ status: 201, body: { ...info.items[0], id: 10, status: 'Pending' } }),
    })

    await fireEvent.press(await screen.findByRole('button', { name: 'Mail yaz' }))
    await waitFor(() => expect(app.getPathname()).toBe('/ogrenci/danismana-mail'))
    expect(await screen.findByText('Alıcı: Dr. Öğr. Üyesi Ayşe Kaya')).toBeTruthy()
    expect(screen.getByText('Ders kaydı')).toBeTruthy()
    expect(screen.getByText(/kalan: 4/)).toBeTruthy()

    await fireEvent.press(screen.getByRole('button', { name: 'Gönder' }))
    expect(screen.getByText('Mailin konusunu yazın.')).toBeTruthy()
    expect(count(calls, 'POST /api/emails/to-advisor')).toBe(0)

    await fireEvent.changeText(screen.getByLabelText('Konu'), 'Staj')
    await fireEvent.changeText(screen.getByLabelText('Metin'), 'Görüşebilir miyiz?')
    await fireEvent.press(screen.getByRole('button', { name: 'Gönder' }))

    expect(await screen.findByText(/Mailiniz sıraya alındı/)).toBeTruthy()
    expect(calls.filter((c) => c.key === 'POST /api/emails/to-advisor').map((c) => c.body)).toEqual([
      { subject: 'Staj', body: 'Görüşebilir miyiz?' },
    ])
  })

  it('keeps sending disabled when the daily limit is reached', async () => {
    await openAs('/ogrenci/danismana-mail', { 'GET /api/emails/to-advisor': () => ok({ ...info, sentLast24Hours: 5 }) })

    expect(await screen.findByText(/24 saat içinde en fazla 5 mail/)).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Gönder' })).toBeDisabled()
  })
})
