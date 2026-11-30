import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import type { CurriculumDetail, CurriculumProgress, StudentDetail } from '../../api/types'
import { mockFetch, renderApp, session, user, emptyDocumentsHandler, emptyAppointmentsHandler } from '../../test/utils'

const adminSession = {
  'POST /api/auth/refresh': () => ({
    status: 200,
    body: session(user({ userName: 'bolum.admin', displayName: 'Bölüm Yetkilisi', roles: ['DepartmentAdmin'], advisorId: null, departmentId: 1 })),
  }),
}
const advisorSession = { 'POST /api/auth/refresh': () => ({ status: 200, body: session() }) }
const alertSettings = {
  'GET /api/settings/alerts': () => ({
    status: 200,
    body: { gpaThreshold: 2, absenceMarginWeeks: 1, repeatAttemptThreshold: 3, missingCourseThreshold: 1, isDefault: true, updatedAt: null },
  }),
}

const curriculum: CurriculumDetail = {
  exists: true,
  name: 'Bilgisayar Mühendisliği Lisans Programı',
  graduationEcts: 240,
  updatedAt: '2026-11-20T09:00:00Z',
  courses: [
    { id: 1, courseId: 11, code: 'MAT101', name: 'Matematik I', credit: 4, ects: 6, semester: 1, isMandatory: true },
    { id: 2, courseId: 12, code: 'BM305', name: 'Veritabanı Yönetim Sistemleri', credit: 4, ects: 6, semester: 5, isMandatory: true },
    { id: 3, courseId: 13, code: 'BMS21', name: 'Mobil Programlama (seçmeli)', credit: 3, ects: 3, semester: 5, isMandatory: false },
  ],
}

describe('Ayarlar: müfredat', () => {
  it('lists courses by semester and adds a course from the OBİS catalog', async () => {
    let posted: unknown
    let curriculumCalls = 0
    const calls = mockFetch({
      ...adminSession,
      ...alertSettings,
      'GET /api/curriculum': () => {
        curriculumCalls++
        return { status: 200, body: curriculum }
      },
      'GET /api/courses': ({ query }) => ({
        status: 200,
        body: query.get('search') === 'BM2'
          ? [
              { id: 20, code: 'BM203', name: 'Sayısal Tasarım', credit: 4, ects: 6, inCurriculum: false },
              { id: 12, code: 'BM205', name: 'Elektrik Devreleri', credit: 3, ects: 5, inCurriculum: true },
            ]
          : [],
      }),
      'POST /api/curriculum/courses': ({ body }) => {
        posted = body
        return { status: 201, body: {} }
      },
    })
    renderApp('/ayarlar')

    const semester5 = await screen.findByRole('region', { name: '5. yarıyıl' })
    expect(semester5).toHaveTextContent('9 AKTS')
    expect(within(semester5).getByText('BMS21').closest('tr')).toHaveTextContent('Seçmeli')
    expect(screen.getByText('2 zorunlu (12 AKTS) ve 1 seçmeli ders')).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: /Ders ekle/ }))
    const dialog = await screen.findByRole('dialog', { name: 'Müfredata ders ekle' })
    await userEvent.type(within(dialog).getByLabelText('OBİS ders listesinde ara'), 'BM2')
    await waitFor(() => expect(within(dialog).getByRole('option', { name: 'BM203 — Sayısal Tasarım (6 AKTS)' })).toBeInTheDocument())
    expect(within(dialog).queryByRole('option', { name: /BM205/ })).not.toBeInTheDocument()   // müfredatta zaten var
    expect(calls.some((c) => c.key === 'GET /api/courses' && c.query.get('search') === 'BM2')).toBe(true)

    await userEvent.selectOptions(within(dialog).getByLabelText('Ders'), '20')
    await userEvent.selectOptions(within(dialog).getByLabelText('Yarıyıl'), '3')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Ekle' }))

    await waitFor(() => expect(posted).toEqual({ courseId: 20, semester: 3, isMandatory: true }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(curriculumCalls).toBeGreaterThan(1)                                                   // liste yenilendi
  })

  it('requires a course selection and confirms removal', async () => {
    let deleted = false
    mockFetch({
      ...adminSession,
      ...alertSettings,
      'GET /api/curriculum': () => ({ status: 200, body: curriculum }),
      'GET /api/courses': () => ({ status: 200, body: [] }),
      'DELETE /api/curriculum/courses/2': () => {
        deleted = true
        return { status: 204 }
      },
    })
    renderApp('/ayarlar')

    await userEvent.click(await screen.findByRole('button', { name: /Ders ekle/ }))
    const addDialog = await screen.findByRole('dialog')
    await userEvent.click(within(addDialog).getByRole('button', { name: 'Ekle' }))
    expect(within(addDialog).getByText('Bir ders seçin.')).toBeInTheDocument()
    await userEvent.click(within(addDialog).getByRole('button', { name: 'Vazgeç' }))

    await userEvent.click(screen.getByRole('button', { name: 'Kaldır: BM305' }))
    const confirm = await screen.findByRole('dialog', { name: 'Dersi müfredattan kaldır' })
    expect(confirm).toHaveTextContent('BM305 Veritabanı Yönetim Sistemleri müfredattan kaldırılsın mı?')
    await userEvent.click(within(confirm).getByRole('button', { name: 'Kaldır' }))
    await waitFor(() => expect(deleted).toBe(true))
  })

  it('creates the curriculum when the department has none', async () => {
    let saved: unknown
    mockFetch({
      ...adminSession,
      ...alertSettings,
      'GET /api/curriculum': () => ({
        status: 200,
        body: { exists: false, name: 'Bilgisayar Mühendisliği Lisans Programı', graduationEcts: 240, updatedAt: null, courses: [] },
      }),
      'PUT /api/curriculum': ({ body }) => {
        saved = body
        return { status: 200, body: { ...curriculum, courses: [] } }
      },
    })
    renderApp('/ayarlar')

    expect(await screen.findByText(/Bölüm müfredatı henüz girilmedi/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Ders ekle/ })).not.toBeInTheDocument()

    await userEvent.clear(screen.getByLabelText("Mezuniyet AKTS'si"))
    await userEvent.type(screen.getByLabelText("Mezuniyet AKTS'si"), '0')
    await userEvent.click(screen.getByRole('button', { name: 'Müfredatı oluştur' }))
    expect(screen.getByText('1 ile 400 arasında tam sayı girin.')).toBeInTheDocument()

    await userEvent.clear(screen.getByLabelText("Mezuniyet AKTS'si"))
    await userEvent.type(screen.getByLabelText("Mezuniyet AKTS'si"), '240')
    await userEvent.click(screen.getByRole('button', { name: 'Müfredatı oluştur' }))
    await waitFor(() => expect(saved).toEqual({ name: 'Bilgisayar Mühendisliği Lisans Programı', graduationEcts: 240 }))
    expect(await screen.findByRole('button', { name: /Ders ekle/ })).toBeInTheDocument()
  })
})

describe('Öğrenci detayı: eksik zorunlu dersler', () => {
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
    currentCourses: [],
    advisor: null,
    obisLastSyncedAt: null,
  }

  const progress: CurriculumProgress = {
    hasCurriculum: true,
    curriculumName: 'BM Lisans',
    graduationEcts: 240,
    totalEcts: 128,
    mandatoryCount: 42,
    mandatoryPassed: 38,
    currentSemester: 5,
    missing: [
      { code: 'MAT101', name: 'Matematik I', ects: 6, semester: 1, status: 'Failed', isOverdue: true, isOfferedThisTerm: true },
      { code: 'BM204', name: 'Bilgisayar Organizasyonu', ects: 6, semester: 4, status: 'NotTaken', isOverdue: true, isOfferedThisTerm: false },
      { code: 'BM305', name: 'Veritabanı Yönetim Sistemleri', ects: 6, semester: 5, status: 'EnrolledNow', isOverdue: false, isOfferedThisTerm: true },
      { code: 'BM401', name: 'Bitirme Projesi I', ects: 6, semester: 7, status: 'NotTaken', isOverdue: false, isOfferedThisTerm: false },
    ],
  }

  function renderDetail(progressBody: CurriculumProgress, alertItems: unknown[] = []) {
    mockFetch({
      ...advisorSession,
      'GET /api/students/1': () => ({ status: 200, body: detail }),
      'GET /api/students/1/meeting-notes': () => ({ status: 200, body: { items: [], totalCount: 0, page: 1, pageSize: 10, canCreate: true } }),
      'GET /api/students/1/alerts': () => ({ status: 200, body: { items: alertItems, followUp: null, gpaThreshold: 2 } }),
      'GET /api/students/1/curriculum-progress': () => ({ status: 200, body: progressBody }),
      ...emptyDocumentsHandler,
      ...emptyAppointmentsHandler,
    })
    renderApp('/ogrencilerim/1')
  }

  it('groups missing mandatory courses and marks the ones offered this term', async () => {
    renderDetail(progress)

    expect(await screen.findByText(/38 \/ 42 zorunlu ders tamamlandı · 128 \/ 240 AKTS/)).toBeInTheDocument()
    const overdue = screen.getByRole('region', { name: 'Geride kalan' })
    const math = within(overdue).getByText('MAT101').closest('tr')!
    expect(math).toHaveTextContent('Geçemedi')
    expect(math).toHaveTextContent('Bu dönem açık')
    const org = within(overdue).getByText('BM204').closest('tr')!
    expect(org).toHaveTextContent('Hiç almadı')
    expect(org).not.toHaveTextContent('Bu dönem açık')                     // açılmamış ders vurgulanmaz

    // İleriki yarıyıllar kapalı başlar, istenince açılır (eksiklerin hepsi gösterilir)
    const upcoming = screen.getByRole('region', { name: 'Bu yarıyıl ve sonrası' })
    expect(within(upcoming).queryByText('BM401')).not.toBeInTheDocument()
    await userEvent.click(within(upcoming).getByRole('button', { name: 'Göster' }))
    expect(within(upcoming).getByText('BM305').closest('tr')).toHaveTextContent('Bu dönem alıyor')
    expect(within(upcoming).getByText('BM401')).toBeInTheDocument()
  })

  it('explains when the department has no curriculum', async () => {
    renderDetail({ ...progress, hasCurriculum: false, curriculumName: null, missing: [] })

    expect(await screen.findByText('Bölüm müfredatı henüz girilmedi; eksik dersler hesaplanamıyor.')).toBeInTheDocument()
  })

  it('shows the missing course alert with the counted courses', async () => {
    renderDetail(progress, [
      {
        id: 9,
        type: 'MissingMandatoryCourses',
        courseCode: null,
        courseName: null,
        gpa: null,
        absenceCount: null,
        absenceLimit: null,
        attemptNumber: null,
        createdAt: '2026-11-17T00:00:00Z',
        discussedAt: null,
        discussedMeetingDate: null,
        missingCourseCodes: ['MAT101'],
      },
    ])

    expect(await screen.findByText('Geride kalan zorunlu ders (1)')).toBeInTheDocument()
    expect(screen.getByText(/MAT101 · bu dönem açık ama alınmıyor/)).toBeInTheDocument()
  })
})
