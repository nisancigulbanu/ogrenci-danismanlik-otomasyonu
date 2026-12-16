import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import type { AppointmentAcknowledgementItem } from '../../api/types'
import { emptyStudentDashboardHandler, mockFetch, renderApp, session, user } from '../../test/utils'

const studentSession = {
  'POST /api/auth/refresh': () => ({
    status: 200,
    body: session(user({ userName: '220201034', displayName: 'Mehmet Yılmaz', roles: ['Student'], studentId: 1, advisorId: null })),
  }),
}

const approved: AppointmentAcknowledgementItem = {
  id: 11,
  kind: 'Approved',
  status: 'Approved',
  advisorName: 'Dr. Öğr. Üyesi Ayşe Kaya',
  meetingType: 'InPerson',
  topic: 'AcademicStatus',
  topicTitle: null,
  date: '2026-12-21',
  startTime: '10:00:00',
  endTime: '10:20:00',
  previousDate: null,
  previousStartTime: null,
  responseNote: null,
}

const rescheduled: AppointmentAcknowledgementItem = {
  ...approved,
  id: 12,
  kind: 'Rescheduled',
  status: 'Proposed',
  date: '2026-12-23',
  startTime: '14:00:00',
  endTime: '14:20:00',
  previousDate: '2026-12-22',
  previousStartTime: '09:00:00',
  responseNote: 'O saatte kurul toplantım var.',
}

describe('Zorunlu randevu bilgilendirmesi (Salı revizyonu, madde 3)', () => {
  it('cannot be closed with escape or a click outside, only with the acknowledge button', async () => {
    let pending = [approved]
    const calls = mockFetch({
      ...studentSession,
      ...emptyStudentDashboardHandler,
      'GET /api/appointments/acknowledgements': () => ({ status: 200, body: pending }),
      'POST /api/appointments/11/acknowledge': () => {
        pending = []
        return { status: 204 }
      },
    })
    renderApp('/ana-sayfa')

    const dialog = await screen.findByRole('dialog', { name: 'Randevunuz onaylandı' })
    expect(within(dialog).getByText(/Pazartesi 21 Aralık, 10:00–10:20/)).toBeInTheDocument()
    expect(within(dialog).queryByRole('button', { name: 'Kapat' })).not.toBeInTheDocument()
    // Odak doğrudan onay düğmesinde
    expect(within(dialog).getByRole('button', { name: 'Okudum, anladım' })).toHaveFocus()

    fireEvent.keyDown(document, { key: 'Escape' })
    fireEvent.click(dialog.parentElement!)
    expect(screen.getByRole('dialog', { name: 'Randevunuz onaylandı' })).toBeInTheDocument()

    // Tab ve Shift+Tab odağı pencerenin dışına (arkadaki sayfaya) taşımaz
    await userEvent.tab()
    expect(within(dialog).getByRole('button', { name: 'Okudum, anladım' })).toHaveFocus()
    await userEvent.tab({ shift: true })
    expect(within(dialog).getByRole('button', { name: 'Okudum, anladım' })).toHaveFocus()

    await userEvent.click(within(dialog).getByRole('button', { name: 'Okudum, anladım' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(calls.some((c) => c.key === 'POST /api/appointments/11/acknowledge')).toBe(true)
  })

  it('shows the old and the new time of a time change, one notice after another', async () => {
    let pending = [rescheduled, approved]
    mockFetch({
      ...studentSession,
      ...emptyStudentDashboardHandler,
      'GET /api/appointments/acknowledgements': () => ({ status: 200, body: pending }),
      'POST /api/appointments/12/acknowledge': () => {
        pending = [approved]
        return { status: 204 }
      },
    })
    renderApp('/ana-sayfa')

    const dialog = await screen.findByRole('dialog', { name: 'Randevu saatiniz değişti' })
    expect(within(dialog).getByText('2 bildirimden 1.')).toBeInTheDocument()
    expect(within(dialog).getByText('Eski saat')).toBeInTheDocument()
    expect(within(dialog).getByText(/Salı 22 Aralık, 09:00/)).toBeInTheDocument()
    expect(within(dialog).getByText('Yeni saat')).toBeInTheDocument()
    expect(within(dialog).getByText(/Çarşamba 23 Aralık, 14:00–14:20/)).toBeInTheDocument()
    expect(within(dialog).getByText('O saatte kurul toplantım var.')).toBeInTheDocument()
    expect(within(dialog).getByText(/Randevularım sayfasından kabul edebilir/)).toBeInTheDocument()

    await userEvent.click(within(dialog).getByRole('button', { name: 'Okudum, anladım' }))
    expect(await screen.findByRole('dialog', { name: 'Randevunuz onaylandı' })).toBeInTheDocument()
  })

  it('sends the time it showed and shows the new time when the advisor changed it again meanwhile', async () => {
    const changedAgain = { ...rescheduled, date: '2026-12-24', startTime: '11:00:00', endTime: '11:20:00' }
    let pending = [rescheduled]
    const sent: unknown[] = []
    mockFetch({
      ...studentSession,
      ...emptyStudentDashboardHandler,
      'GET /api/appointments/acknowledgements': () => ({ status: 200, body: pending }),
      'POST /api/appointments/12/acknowledge': ({ body }) => {
        sent.push(body)
        if (sent.length === 1) {
          // Kutu açıkken danışman saati yeniden değiştirdi
          pending = [changedAgain]
          return { status: 409, body: { title: 'Danışmanınız randevunun saatini az önce yeniden değiştirdi.' } }
        }
        pending = []
        return { status: 204 }
      },
    })
    renderApp('/ana-sayfa')

    const dialog = await screen.findByRole('dialog', { name: 'Randevu saatiniz değişti' })
    await userEvent.click(within(dialog).getByRole('button', { name: 'Okudum, anladım' }))

    expect(await screen.findByText(/az önce yeniden değiştirdi/)).toBeInTheDocument()
    expect(await screen.findByText(/Perşembe 24 Aralık, 11:00–11:20/)).toBeInTheDocument()
    expect(sent[0]).toEqual({ date: '2026-12-23', startTime: '14:00:00' })

    await userEvent.click(screen.getByRole('button', { name: 'Okudum, anladım' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(sent[1]).toEqual({ date: '2026-12-24', startTime: '11:00:00' })
  })
})
