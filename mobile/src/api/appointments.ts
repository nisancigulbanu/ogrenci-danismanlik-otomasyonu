import { apiFetch } from './client'
import type { Appointment, AppointmentPage, AppointmentSlots, AppointmentView, CreateAppointmentRequest } from './types'

/** Durum değiştiren işlemler (öğrencinin kullandıkları): accept, cancel */
const post = (id: number, action: string, body: object = {}) =>
  apiFetch<Appointment>(`/api/appointments/${id}/${action}`, { method: 'POST', body: JSON.stringify(body) })

/** Web'deki web/src/api/appointments.ts ile aynı uç noktalar (öğrencinin kullandığı kısım). */
export const appointmentsApi = {
  slots: (weekStart?: string) =>
    apiFetch<AppointmentSlots>(`/api/appointment-slots${weekStart ? `?weekStart=${weekStart}` : ''}`),
  list: (view: AppointmentView, page = 1, pageSize = 20) =>
    apiFetch<AppointmentPage>(`/api/appointments?view=${view}&page=${page}&pageSize=${pageSize}`),
  create: (request: CreateAppointmentRequest) =>
    apiFetch<Appointment>('/api/appointments', { method: 'POST', body: JSON.stringify(request) }),
  accept: (id: number) => post(id, 'accept'),
  cancel: (id: number, note: string | null) => post(id, 'cancel', { note }),
}
