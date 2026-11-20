import { screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { AdvisorDashboard, DashboardStudent } from '../../api/types'
import { alertBadgeLabel, attentionReasons, classYearRange, dashboardSummary, studentBadge } from '../../lib/dashboard'
import { emptyAdvisorDashboard, mockFetch, renderApp, session } from '../../test/utils'

const advisorSession = { 'POST /api/auth/refresh': () => ({ status: 200, body: session() }) }

function student(overrides: Partial<DashboardStudent>): DashboardStudent {
  return {
    id: 1,
    studentNumber: '220201034',
    firstName: 'Mehmet',
    lastName: 'Yılmaz',
    classYear: 3,
    lastMeetingDate: '2026-10-14',
    requiresFollowUp: false,
    alerts: [],
    ...overrides,
  }
}

const emptyDashboard = emptyAdvisorDashboard

const dashboard: AdvisorDashboard = {
  ...emptyDashboard,
  studentCount: 42,
  minClassYear: 1,
  maxClassYear: 4,
  attentionCount: 7,
  attentionAlertTypes: ['LowGpa', 'AbsenceNearLimit', 'CourseRepeat'],
  followUpCount: 3,
  overdueFollowUpCount: 1,
  attentionStudents: [
    student({
      id: 1,
      lastMeetingDate: null,
      alerts: [
        { type: 'LowGpa', count: 1, undiscussedCount: 1, gpa: 1.84, maxAttempt: null, missingCount: null },
        { type: 'AbsenceNearLimit', count: 2, undiscussedCount: 2, gpa: null, maxAttempt: null, missingCount: null },
      ],
    }),
    student({
      id: 2,
      firstName: 'Emre',
      lastName: 'Demir',
      studentNumber: '210201087',
      classYear: 4,
      lastMeetingDate: '2026-09-18',
      alerts: [{ type: 'CourseRepeat', count: 1, undiscussedCount: 1, gpa: null, maxAttempt: 2, missingCount: null }],
    }),
    student({
      id: 3,
      firstName: 'Elif',
      lastName: 'Şahin',
      alerts: [{ type: 'LowGpa', count: 1, undiscussedCount: 0, gpa: 1.96, maxAttempt: null, missingCount: null }],
    }),
    student({ id: 4, firstName: 'Ece', lastName: 'Kurt', requiresFollowUp: true }),
  ],
  plannedCount: 6,
  plannedMeetings: [
    { studentId: 4, studentNumber: '230201004', firstName: 'Ece', lastName: 'Kurt', nextMeetingDate: '2026-11-17', isOverdue: true, topic: 'AcademicStatus' },
    { studentId: 5, studentNumber: '230201005', firstName: 'Can', lastName: 'Öztürk', nextMeetingDate: '2026-11-23', isOverdue: false, topic: 'Internship' },
  ],
}

describe('danışman paneli', () => {
  it('shows greeting, KPIs and summary', async () => {
    mockFetch({ ...advisorSession, 'GET /api/advisor/dashboard': () => ({ status: 200, body: dashboard }) })

    renderApp('/panel')

    expect(await screen.findByRole('heading', { name: 'Hoş geldiniz, Ayşe Hoca' })).toBeInTheDocument()
    expect(screen.getByText('20 Kasım 2026, Cuma · 7 öğrenci dikkat gerektiriyor · 1 takip görüşmesi gecikti')).toBeInTheDocument()
    expect(screen.getByText('Danışmanlıktaki öğrenci').closest('div')?.parentElement).toHaveTextContent('42')
    expect(screen.getByText('1–4. sınıf')).toBeInTheDocument()
    expect(screen.getByText('GANO, devamsızlık, ders tekrarı')).toBeInTheDocument()
    expect(screen.getByText('1 görüşme gecikti')).toBeInTheDocument()
    // Randevu ve mesaj KPI'ları yok (3.1 ve askıdaki mesajlaşma)
    expect(screen.queryByText(/randevu talebi/i)).not.toBeInTheDocument()
    expect(screen.queryByText(/mesaj/i)).not.toBeInTheDocument()
  })

  it('lists attention students with badges and links', async () => {
    mockFetch({ ...advisorSession, 'GET /api/advisor/dashboard': () => ({ status: 200, body: dashboard }) })

    renderApp('/panel')

    const card = (await screen.findByRole('heading', { name: 'Dikkat gerektiren öğrenciler' })).closest('section')!
    const rows = within(card).getAllByRole('listitem')
    expect(rows).toHaveLength(4)

    expect(within(rows[0]!).getByRole('link', { name: 'Mehmet Yılmaz' })).toHaveAttribute('href', '/ogrencilerim/1')
    expect(rows[0]).toHaveTextContent('220201034 · 3. sınıf · Görüşme yok')
    expect(within(rows[0]!).getByText('GANO 1.84')).toBeInTheDocument()
    expect(rows[0]).toHaveTextContent('+1')
    expect(rows[0]).toHaveTextContent('2 derste devamsızlık')       // ekran okuyucu metninde

    expect(rows[1]).toHaveTextContent('Son görüşme 18 Eyl 2026')
    expect(within(rows[1]!).getByText('Ders tekrarı (2.)')).toBeInTheDocument()
    expect(within(rows[2]!).getByText('GANO 1.96 · görüşüldü')).toBeInTheDocument()
    expect(within(rows[3]!).getByText('Takip')).toBeInTheDocument()

    expect(within(card).getByRole('link', { name: 'Tümünü gör (7)' })).toHaveAttribute('href', '/ogrencilerim?durum=dikkat')
  })

  it('shows planned meetings with overdue first', async () => {
    mockFetch({ ...advisorSession, 'GET /api/advisor/dashboard': () => ({ status: 200, body: dashboard }) })

    renderApp('/panel')

    const card = (await screen.findByRole('heading', { name: 'Planlanan görüşmeler' })).closest('section')!
    const rows = within(card).getAllByRole('listitem')
    expect(rows[0]).toHaveTextContent('Ece Kurt')
    expect(rows[0]).toHaveTextContent('17 Kas 2026 · Akademik durum')
    expect(within(rows[0]!).getByText('Gecikti')).toBeInTheDocument()
    expect(within(rows[1]!).queryByText('Gecikti')).not.toBeInTheDocument()
    expect(rows[1]).toHaveTextContent('PZT')
    expect(within(card).getByText('4 görüşme daha')).toBeInTheDocument()
  })

  it('shows empty states', async () => {
    mockFetch({ ...advisorSession, 'GET /api/advisor/dashboard': () => ({ status: 200, body: emptyDashboard }) })

    renderApp('/panel')

    expect(await screen.findByText('Dikkat gerektiren öğrenci yok.')).toBeInTheDocument()
    expect(screen.getByText('Planlanmış görüşme yok.')).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: /Tümünü gör/ })).not.toBeInTheDocument()
    expect(screen.getByText('Şu an uyarı yok')).toBeInTheDocument()
  })

  it('shows server error message', async () => {
    mockFetch({
      ...advisorSession,
      'GET /api/advisor/dashboard': () => ({ status: 403, body: { title: 'Danışman panelini yalnızca danışmanlar görebilir.' } }),
    })

    renderApp('/panel')

    expect(await screen.findByRole('alert')).toHaveTextContent('Danışman panelini yalnızca danışmanlar görebilir.')
  })
})

describe('panel metinleri', () => {
  it('builds badge labels from alert values', () => {
    const base = { count: 1, undiscussedCount: 1, gpa: null, maxAttempt: null, missingCount: null }
    expect(alertBadgeLabel({ ...base, type: 'LowGpa', gpa: 1.9 })).toBe('GANO 1.90')
    expect(alertBadgeLabel({ ...base, type: 'AbsenceNearLimit', count: 2 })).toBe('2 derste devamsızlık')
    expect(alertBadgeLabel({ ...base, type: 'CourseRepeat', maxAttempt: 3 })).toBe('Ders tekrarı (3.)')
    expect(alertBadgeLabel({ ...base, type: 'CourseRepeat', count: 2, maxAttempt: 3 })).toBe('2 derste tekrar')
    expect(alertBadgeLabel({ ...base, type: 'MissingMandatoryCourses', missingCount: 3 })).toBe('3 zorunlu ders eksik')
  })

  it('counts follow-up as an extra reason', () => {
    const badge = studentBadge(
      student({
        requiresFollowUp: true,
        alerts: [{ type: 'LowGpa', count: 1, undiscussedCount: 1, gpa: 1.5, maxAttempt: null, missingCount: null }],
      }),
    )
    expect(badge).toEqual({ label: 'GANO 1.50', tone: 'warning', extraCount: 1, fullText: 'GANO 1.50, Takip işareti' })
  })

  it('formats class range, reasons and summary', () => {
    expect(classYearRange(3, 3)).toBe('3. sınıf')
    expect(classYearRange(null, null)).toBe('')
    expect(attentionReasons({ ...emptyDashboard, attentionCount: 2 })).toBe('Takip işaretli görüşmeler')
    expect(attentionReasons({ ...emptyDashboard, attentionCount: 1, attentionAlertTypes: ['MissingMandatoryCourses'] })).toBe('Eksik ders')
    expect(dashboardSummary(emptyDashboard)).toBe('Dikkat gerektiren öğrenci yok')
  })
})
