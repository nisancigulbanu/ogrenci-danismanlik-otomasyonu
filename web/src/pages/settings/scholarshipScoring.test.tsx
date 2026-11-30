import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import type { ScholarshipScoringConfig, StudentDetail } from '../../api/types'
import { defaultScoringSettings, sampleScore } from '../../test/scoringFixtures'
import { emptyAppointmentsHandler, emptyDocumentsHandler, mockFetch, renderApp, session, user } from '../../test/utils'

const adminSession = {
  'POST /api/auth/refresh': () => ({
    status: 200,
    body: session(user({ userName: 'bolum.admin', displayName: 'Bölüm Yetkilisi', roles: ['DepartmentAdmin'], advisorId: null, departmentId: 1 })),
  }),
}
const advisorSession = { 'POST /api/auth/refresh': () => ({ status: 200, body: session() }) }
const settingsPageHandlers = {
  'GET /api/settings/alerts': () => ({
    status: 200,
    body: { gpaThreshold: 2, absenceMarginWeeks: 1, repeatAttemptThreshold: 3, missingCourseThreshold: 1, isDefault: true, updatedAt: null },
  }),
  'GET /api/curriculum': () => ({ status: 200, body: { exists: false, name: null, graduationEcts: 240, updatedAt: null, courses: [] } }),
}

function scoringForm() {
  return screen.getByRole('form', { name: 'Burs puanlama ayarları' })
}

describe('Ayarlar: burs puanlaması', () => {
  it('starts from the form defaults, warns about the missing minimum wage and saves changes', async () => {
    let saved: ScholarshipScoringConfig | undefined
    mockFetch({
      ...adminSession,
      ...settingsPageHandlers,
      'PUT /api/settings/scholarship-scoring': ({ body }) => {
        saved = body as ScholarshipScoringConfig
        return { status: 200, body: { settings: saved, updatedAt: '2026-12-01T10:00:00Z' } }
      },
    })
    const u = userEvent.setup()
    renderApp('/ayarlar')

    const form = await screen.findByRole('form', { name: 'Burs puanlama ayarları' })
    expect(within(form).getByText(/Net asgari ücret girilmedi/)).toBeInTheDocument()
    expect(within(form).getByLabelText('Yemek bursu eşiği')).toHaveValue('60')
    expect(within(form).getByLabelText('1. dilim puanı')).toHaveValue('40')
    expect(within(form).getByLabelText('Yüksek dilim: GANO en az')).toHaveValue('3.00')
    for (const title of ['A. Kişi başı gelir', 'B. Aile ve sosyal durum', 'C. Barınma', 'D. Okuyan kardeş', 'E. Öğrencinin geliri ve bursu', 'F. GANO']) {
      expect(within(form).getByRole('group', { name: title })).toBeInTheDocument()
    }

    await u.type(within(form).getByLabelText('Net asgari ücret (TL)'), '22.104,67')
    await u.clear(within(form).getByLabelText('Yemek bursu eşiği'))
    await u.type(within(form).getByLabelText('Yemek bursu eşiği'), '55')
    await u.click(within(form).getByRole('button', { name: 'Burs ayarlarını kaydet' }))

    expect(await screen.findByText(/Burs puanlama ayarları kaydedildi/)).toBeInTheDocument()
    expect(saved).toEqual({ ...defaultScoringSettings, netMinimumWage: 22104.67, needThreshold: 55 })
  })

  it('checks numbers on the page and shows server field errors next to the fields', async () => {
    const calls = mockFetch({
      ...adminSession,
      ...settingsPageHandlers,
      'PUT /api/settings/scholarship-scoring': () => ({
        status: 400,
        body: { title: 'Ayarlarda düzeltilmesi gereken alanlar var.', errors: { familyRentPoints: 'Ailesi kirada puanı kategorinin üst sınırını (15) aşamaz.' } },
      }),
    })
    const u = userEvent.setup()
    renderApp('/ayarlar')
    await screen.findByRole('form', { name: 'Burs puanlama ayarları' })

    await u.clear(within(scoringForm()).getByLabelText('KYK yurdu'))
    await u.type(within(scoringForm()).getByLabelText('KYK yurdu'), 'beş')
    await u.click(within(scoringForm()).getByRole('button', { name: 'Burs ayarlarını kaydet' }))
    expect(within(scoringForm()).getByText('Tam sayı girin.')).toBeInTheDocument()
    expect(calls.some((c) => c.key === 'PUT /api/settings/scholarship-scoring')).toBe(false)

    await u.clear(within(scoringForm()).getByLabelText('KYK yurdu'))
    await u.type(within(scoringForm()).getByLabelText('KYK yurdu'), '5')
    await u.clear(within(scoringForm()).getByLabelText('Ailesi kirada'))
    await u.type(within(scoringForm()).getByLabelText('Ailesi kirada'), '30')
    await u.click(within(scoringForm()).getByRole('button', { name: 'Burs ayarlarını kaydet' }))

    expect(await screen.findByText('Ailesi kirada puanı kategorinin üst sınırını (15) aşamaz.')).toBeInTheDocument()
    expect(within(scoringForm()).getByLabelText('Ailesi kirada')).toHaveAttribute('aria-invalid', 'true')
  })
})

const detail = {
  id: 1,
  studentNumber: '220201034',
  firstName: 'Mehmet',
  lastName: 'Yılmaz',
  departmentName: 'Bilgisayar Mühendisliği',
  classYear: 3,
  status: 'Active',
  educationType: 'Day',
  canGraduate: false,
  hasDisciplinaryPenalty: true,
  exceedsNormalDuration: false,
  isActive: true,
  email: '220201034@ogr.selcuk.edu.tr',
  enrolledOn: '2023-09-01',
  gpa: 2.5,
  totalEcts: 120,
  graduationEcts: 240,
  lastTermGpa: 2.4,
  currentTermLabel: null,
  currentTermEcts: 0,
  currentCourses: [],
  termResults: [],
  advisor: null,
  lastSyncedAt: '2026-11-30T00:00:00Z',
  gpaRiskThreshold: 2,
} as unknown as StudentDetail

const detailHandlers = {
  'GET /api/students/1': () => ({ status: 200, body: detail }),
  'GET /api/students/1/curriculum-progress': () => ({ status: 200, body: { hasCurriculum: false, curriculumName: null, graduationEcts: 240, totalEcts: 0, mandatoryCount: 0, mandatoryPassed: 0, currentSemester: 5, missing: [] } }),
  ...emptyDocumentsHandler,
  ...emptyAppointmentsHandler,
  'GET /api/students/1/alerts': () => ({ status: 200, body: { items: [], followUp: null, gpaThreshold: 2 } }),
  'GET /api/students/1/meeting-notes': () => ({ status: 200, body: { items: [], totalCount: 0, page: 1, pageSize: 10, canCreate: true } }),
}

describe('Öğrenci detayı: burs puanı', () => {
  it('shows the category breakdown, need badge, priority group and pre-screening warning', async () => {
    mockFetch({ ...advisorSession, ...detailHandlers, 'GET /api/students/1/scholarship-score': () => ({ status: 200, body: sampleScore }) })

    renderApp('/ogrencilerim/1')

    const card = (await screen.findByRole('heading', { name: 'Burs puanı' })).closest('section') as HTMLElement
    expect(await within(card).findByLabelText('Toplam puan 87 / 100')).toBeInTheDocument()
    const badges = within(card).getByRole('list', { name: 'Burs durumu' })
    expect(within(badges).getByText('Yemek bursu ihtiyacı var')).toBeInTheDocument()
    expect(within(badges).getByText('Öncelikli: Şehit/gazi yakını')).toBeInTheDocument()
    expect(within(badges).getByText('Disiplin cezası var (OBİS)')).toBeInTheDocument()
    const rowA = within(card).getByText('A. Kişi başı gelir').closest('tr')!
    expect(rowA).toHaveTextContent("30 / 40")
    expect(rowA).toHaveTextContent("kişi başı 6.500 TL, net asgari ücretin %29,5'i")
    expect(within(card).getByText('+20')).toBeInTheDocument()
  })

  it('explains why the score is missing and links department admins to the settings', async () => {
    const missingWage = {
      ...sampleScore,
      total: null,
      needsMealScholarship: null,
      reason: 'Net asgari ücret ayarlardan girilmeli; kişi başı gelir ve toplam puan hesaplanamıyor.',
      categories: sampleScore.categories.map((c) => (c.code === 'A' ? { ...c, points: null } : c)),
    }
    mockFetch({ ...adminSession, ...detailHandlers, 'GET /api/students/1/scholarship-score': () => ({ status: 200, body: missingWage }) })

    renderApp('/ogrenciler/1')

    const card = (await screen.findByRole('heading', { name: 'Burs puanı' })).closest('section') as HTMLElement
    expect(await within(card).findByText(/Net asgari ücret ayarlardan girilmeli/)).toBeInTheDocument()
    expect(within(card).getByRole('link', { name: 'Ayarlara git' })).toHaveAttribute('href', '/ayarlar')
    expect(within(card).getByText('A. Kişi başı gelir').closest('tr')).toHaveTextContent('— / 40')
    expect(within(card).queryByText('Yemek bursu ihtiyacı var')).not.toBeInTheDocument()
  })
})
