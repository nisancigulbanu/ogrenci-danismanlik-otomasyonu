import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import type { Appointment, StudentDetail, StudentListItem, StudentPage } from '../../api/types'
import { draftForm, filledForm } from '../../test/infoFormFixtures'
import { mockFetch, renderApp, session, user, emptyDocumentsHandler, emptyAppointmentsHandler } from '../../test/utils'

const advisorSession = { 'POST /api/auth/refresh': () => ({ status: 200, body: session() }) }
const noNotes = {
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
    canGraduate: false,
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
  advisor: { id: 1, title: 'Dr. Öğr. Üyesi', firstName: 'Ayşe', lastName: 'Kaya', email: 'ayse.kaya@ornek.edu.tr' },
  obisLastSyncedAt: '2026-11-17T00:00:00Z',
  consentStatus: 'Given',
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

  it('filters by OBS education status and "can graduate" together and keeps them in the address bar', async () => {
    const calls = mockFetch({
      ...advisorSession,
      'GET /api/students': () => ({ status: 200, body: page([item({ status: 'Erasmus', canGraduate: true })]) }),
    })
    renderApp('/ogrencilerim')
    await screen.findByText('Danışmanlığınızdaki 1 öğrenci')

    await userEvent.selectOptions(screen.getByLabelText('Öğrenim durumu (OBS)'), 'erasmus')
    await userEvent.selectOptions(screen.getByLabelText('Mezun olabilir (OBS)'), 'evet')

    await waitFor(() => {
      const last = calls.filter((c) => c.key === 'GET /api/students').at(-1)!.query
      expect(last.get('obisStatus')).toBe('Erasmus')
      expect(last.get('canGraduate')).toBe('true')
      expect(last.get('status')).toBeNull()                     // takip filtresinden bağımsız
    })
    const row = screen.getByText('Mehmet Yılmaz').closest('tr')!
    expect(within(row).getByText('Erasmus')).toBeInTheDocument()
    expect(within(row).getByText('Mezun olabilir')).toBeInTheDocument()
  })

  it('reads OBS filters from the address bar and ignores unknown values', async () => {
    const calls = mockFetch({ ...advisorSession, 'GET /api/students': () => ({ status: 200, body: page([item()]) }) })

    renderApp('/ogrencilerim?ogrenimDurumu=dondurmus&mezunOlabilir=bilinmeyen')

    await screen.findByText('Danışmanlığınızdaki 1 öğrenci')
    const last = calls.filter((c) => c.key === 'GET /api/students').at(-1)!.query
    expect(last.get('obisStatus')).toBe('Frozen')
    expect(last.get('canGraduate')).toBeNull()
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

const departmentSession = {
  'POST /api/auth/refresh': () => ({
    status: 200,
    body: session(user({ roles: ['DepartmentAdmin'], displayName: 'Bölüm Başkanı', advisorId: null, departmentId: 1 })),
  }),
}

describe('Bölüm başkanı listesi', () => {
  it('shows the same data as advisors plus the advisor column and links to the detail page', async () => {
    const calls = mockFetch({
      ...departmentSession,
      'GET /api/students': () => ({
        status: 200,
        body: page([item(), item({ id: 2, firstName: 'Can', lastName: 'Öztürk', advisorName: null, status: 'Graduated', gpaAtRisk: false })]),
      }),
    })

    renderApp('/ogrenciler')

    const table = await screen.findByRole('table')
    expect(within(table).getByText('GANO')).toBeInTheDocument()
    expect(within(table).getByText('Danışman')).toBeInTheDocument()
    expect(within(table).getByText('Atanmamış')).toBeInTheDocument()
    expect(within(table).getByText('Mezun')).toBeInTheDocument()
    expect(within(table).getAllByText('Dikkat').length).toBeGreaterThan(0)
    expect(screen.getByRole('link', { name: 'Detay: Can Öztürk' })).toHaveAttribute('href', '/ogrenciler/2')

    // Mezun / kaydı silinmiş seçenekleri ana listede yok; onlar Arşiv'de (Salı revizyonu, madde 2)
    expect(within(screen.getByLabelText('Öğrenim durumu (OBS)')).queryByRole('option', { name: 'Mezun' })).not.toBeInTheDocument()
    await userEvent.selectOptions(screen.getByLabelText('Öğrenim durumu (OBS)'), 'dondurmus')
    await waitFor(() => expect(calls.filter((c) => c.key === 'GET /api/students').at(-1)!.query.get('obisStatus')).toBe('Frozen'))
  })
})

describe('Bölüm başkanı öğrenci detayı', () => {
  it('shows everything the advisor sees, read only', async () => {
    const calls = mockFetch({
      ...departmentSession,
      'GET /api/students/1': () => ({
        status: 200,
        body: { ...detail, status: 'Erasmus', educationType: 'Evening', canGraduate: true, hasDisciplinaryPenalty: true, exceedsNormalDuration: true },
      }),
      ...emptyDocumentsHandler,
      ...emptyAppointmentsHandler,
      'GET /api/students/1/alerts': () => ({ status: 200, body: { items: [], followUp: null, gpaThreshold: 2 } }),
      'GET /api/students/1/meeting-notes': () => ({
        status: 200,
        body: {
          items: [{
            id: 5, studentId: 1, meetingDate: '2026-11-20', meetingType: 'InPerson', topic: 'AcademicStatus',
            summary: 'Eski danışmanın notu.', decision: null, nextStep: null, isSharedWithStudent: false, requiresFollowUp: false,
            nextMeetingDate: null, advisorName: 'Prof. Dr. Eski Danışman', isByFormerAdvisor: true,
            createdAt: '2026-11-20T10:00:00Z', updatedAt: null, canEdit: false, canDelete: false, discussedAlertIds: [],
          }],
          totalCount: 1, page: 1, pageSize: 10, canCreate: false,
        },
      }),
      'GET /api/students/1/advisor-assignments': () => ({
        status: 200,
        body: {
          studentId: 1, studentNumber: '220201034', fullName: 'Mehmet Yılmaz',
          items: [
            { id: 2, advisorId: 1, advisorName: 'Dr. Öğr. Üyesi Ayşe Kaya', startDate: '2026-09-01', endDate: null, source: 'Manual', note: null, isActive: true },
            { id: 1, advisorId: 9, advisorName: 'Prof. Dr. Önceki Danışman', startDate: '2022-09-01', endDate: '2026-08-31', source: 'Obis', note: null, isActive: false },
          ],
        },
      }),
    })

    renderApp('/ogrenciler/1')

    expect(await screen.findByRole('heading', { name: 'Mehmet Yılmaz' })).toBeInTheDocument()
    expect(within(screen.getByRole('navigation', { name: 'Konum' })).getByRole('link', { name: 'Öğrenciler' })).toHaveAttribute('href', '/ogrenciler')
    expect(screen.getByText('Danışman: Dr. Öğr. Üyesi Ayşe Kaya')).toBeInTheDocument()
    // Yeni OBİS alanları: renk tek başına anlam taşımaz, rozetlerin metni var
    const flags = screen.getByRole('list', { name: 'OBS durum bilgileri' })
    for (const text of ['Erasmus', 'Mezun olabilir', 'Disiplin cezası var', 'Normal öğrenim süresini aştı']) {
      expect(within(flags).getByText(text)).toBeInTheDocument()
    }
    expect(screen.getByText(/II\. öğretim/)).toBeInTheDocument()

    // Görüşme notları ve yazarın unvanı/adı görünür, yazma butonları yok
    expect(await screen.findByText('Eski danışmanın notu.')).toBeInTheDocument()
    expect(screen.getByText('Önceki danışman: Prof. Dr. Eski Danışman')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Not ekle/ })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Düzenle/ })).not.toBeInTheDocument()

    // Danışman geçmişi kartı
    expect(await screen.findByText('Prof. Dr. Önceki Danışman')).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Danışman geçmişi' })).toBeInTheDocument()

    // Bilgi formu kartı (5.4): öğrenci henüz doldurmadı
    expect(await screen.findByText('Öğrenci formu henüz açmadı.')).toBeInTheDocument()
    expect(screen.getByText('Açılmadı')).toBeInTheDocument()

    // Randevu işlem bağlantıları bölüm başkanına gösterilmez
    expect(screen.queryByRole('link', { name: 'Randevular ekranı' })).not.toBeInTheDocument()
    expect(calls.some((c) => c.key.endsWith('/curriculum-progress'))).toBe(false)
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
    expect(screen.getByText(/I\. öğretim/)).toBeInTheDocument()
    expect(within(screen.getByRole('list', { name: 'OBS durum bilgileri' })).getByText('Aktif')).toBeInTheDocument()
    expect(screen.queryByText('Mezun olabilir')).not.toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Danışman geçmişi' })).toBeInTheDocument()

    expect(screen.getByText('Bu dönem (2026 Güz)').parentElement).toHaveTextContent('11 AKTS')

    // Ders listesi, transkript ve müfredat kapsam dışıdır (5.9)
    expect(screen.queryByText(/Bu dönem aldığı dersler|transkript|Müfredat|Devamsızlık/i)).not.toBeInTheDocument()

    expect(screen.getByText('2025 Bahar').closest('li')).toHaveTextContent('1.71 (2.00 altı)')
  })

  it('shows the student info form read only, with sections closed until opened', async () => {
    mockFetch({
      ...advisorSession,
      'GET /api/students/1': () => ({ status: 200, body: detail }),
      ...noNotes,
      'GET /api/students/1/info-form': () => ({ status: 200, body: filledForm(1, false) }),
    })
    const u = userEvent.setup()
    renderApp('/ogrencilerim/1')

    const card = (await screen.findByRole('heading', { name: 'Bilgi formu' })).closest('section') as HTMLElement
    expect(await within(card).findByText(/İlk gönderim/)).toBeInTheDocument()
    expect(within(within(card).getByRole('list', { name: 'Öncelikli gruplar' })).getByText('Şehit veya gazi çocuğu')).toBeInTheDocument()
    const identity = within(card).getByText('Kimlik, iletişim ve adres').closest('details')!
    expect(identity).not.toHaveAttribute('open')
    expect(within(identity).getByText('10000000146')).toBeInTheDocument()
    const health = within(card).getByText('Sağlık ve özel durumlar').closest('details')!
    expect(health).not.toHaveAttribute('open')
    await u.click(within(card).getByText('Sağlık ve özel durumlar'))
    expect(health).toHaveAttribute('open')
    expect(within(health).getByText('%40 İşitme')).toBeInTheDocument()
    const family = within(card).getByText('Aile').closest('details')!
    expect(within(family).getByText('25.000,5 TL')).toBeInTheDocument()
    expect(within(family).getByText('Araba')).toBeInTheDocument()
    expect(family).toHaveTextContent('kent dışı 1')
    expect(identity).toHaveTextContent('Ankara')
    expect(within(card).getByText('Baba').closest('details')).toHaveTextContent('Vefat etti (2020)')
    // Burslar (5.5): her kurum ayrı satır, burs/kredi metinle
    const income = within(card).getByText('Burs değerlendirme bilgileri').closest('details')!
    expect(within(income).getByText('KYK Öğrenim Kredisi')).toBeInTheDocument()
    expect(within(income).getByText('Türkiye Diyanet Vakfı')).toBeInTheDocument()
    expect(within(income).getByText('Kredi')).toBeInTheDocument()
    // Form gönderilmiş: fakülte formu PDF'i indirilebilir (6.1); başka düğme yok (salt okunur)
    expect(within(card).getAllByRole('button').map((b) => b.textContent?.trim())).toEqual(['PDF indir'])
    expect(within(card).getByText('Gönderildi')).toBeInTheDocument()
    expect(within(card).getByText('%100 dolu')).toBeInTheDocument()
  })

  it('shows a draft read only with its progress and missing fields, without pdf', async () => {
    mockFetch({
      ...advisorSession,
      'GET /api/students/1': () => ({ status: 200, body: detail }),
      ...noNotes,
      'GET /api/students/1/info-form': () => ({ status: 200, body: draftForm(1, false) }),
    })
    const u = userEvent.setup()
    renderApp('/ogrencilerim/1')

    const card = (await screen.findByRole('heading', { name: 'Bilgi formu' })).closest('section') as HTMLElement
    expect(await within(card).findByText('Taslak · %93')).toBeInTheDocument()
    expect(within(card).getByText(/Taslak — öğrenci henüz göndermedi/)).toBeInTheDocument()
    expect(within(card).getByRole('progressbar', { name: 'Form doluluğu' })).toHaveAttribute('aria-valuenow', '93')
    await u.click(within(card).getByText('Eksik zorunlu alanlar (2)'))
    expect(within(card).getByText('Araç sayısı')).toBeInTheDocument()
    // Cevaplanmamış soru "Yok" değil "—" görünür
    const health = within(card).getByText('Sağlık ve özel durumlar').closest('details')!
    expect(within(health).getByText('Engel durumu').nextElementSibling).toHaveTextContent('—')
    expect(within(card).queryByRole('button', { name: 'PDF indir' })).not.toBeInTheDocument()
  })

  it('downloads the info form pdf of the student', async () => {
    vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: vi.fn(() => 'blob:sahte-pdf'), revokeObjectURL: vi.fn() }))
    const calls = mockFetch({
      ...advisorSession,
      'GET /api/students/1': () => ({ status: 200, body: detail }),
      ...noNotes,
      'GET /api/students/1/info-form': () => ({ status: 200, body: filledForm(1, false) }),
      'GET /api/students/1/info-form/pdf': () => ({ status: 200, body: '%PDF' }),
    })
    const u = userEvent.setup()
    renderApp('/ogrencilerim/1')

    const card = (await screen.findByRole('heading', { name: 'Bilgi formu' })).closest('section') as HTMLElement
    await u.click(await within(card).findByRole('button', { name: 'PDF indir' }))

    await waitFor(() => expect(calls.some((c) => c.key === 'GET /api/students/1/info-form/pdf')).toBe(true))
  })

  it('shows the student photo from the protected endpoint only when there is one', async () => {
    vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: vi.fn(() => 'blob:sahte-foto'), revokeObjectURL: vi.fn() }))
    const calls = mockFetch({
      ...advisorSession,
      'GET /api/students/1': () => ({ status: 200, body: detail }),
      ...noNotes,
      'GET /api/students/1/info-form': () => ({ status: 200, body: { ...filledForm(1, false), photoUploadedAt: '2026-12-01T10:00:00Z' } }),
      'GET /api/students/1/photo': () => ({ status: 200, body: 'jpeg' }),
    })

    renderApp('/ogrencilerim/1')

    expect(await screen.findByRole('img', { name: 'Mehmet Yılmaz fotoğrafı' })).toHaveAttribute('src', 'blob:sahte-foto')
    expect(await screen.findByRole('img', { name: 'Öğrencinin fotoğrafı' })).toBeInTheDocument()
    // Bilgi formu ve fotoğraf, başlık ve kart için birer kez istenir
    expect(calls.filter((c) => c.key === 'GET /api/students/1/photo')).toHaveLength(1)
    expect(calls.filter((c) => c.key === 'GET /api/students/1/info-form')).toHaveLength(1)
  })

  it('shows the student appointments with status badges, paging and a note link for completed ones', async () => {
    const appointment = (overrides: Partial<Appointment>): Appointment => ({
      id: 1, studentId: 1, studentNumber: '220201034', studentFirstName: 'Mehmet', studentLastName: 'Yılmaz',
      advisorName: 'Dr. Öğr. Üyesi Ayşe Kaya', date: '2026-11-25', startTime: '10:00:00', endTime: '10:20:00',
      requestedDate: '2026-11-25', requestedStartTime: '10:00:00', timeChanged: false, meetingType: 'InPerson',
      topic: 'CourseSelection', topicTitle: null, description: null, responseNote: null, status: 'Approved', effectiveStatus: 'Approved',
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
