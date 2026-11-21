import { apiFetch } from './client'
import type {
  Appointment,
  AppointmentPage,
  AppointmentSlots,
  AppointmentView,
  AvailabilityResponse,
  AvailabilityWindow,
  CreateAppointmentRequest,
  ProposeAppointmentRequest,
} from './types'

/** Durum değiştiren işlemler: approve, reject, propose, accept, cancel, complete, no-show */
const post = (id: number, action: string, body: object = {}) =>
  apiFetch<Appointment>(`/api/appointments/${id}/${action}`, { method: 'POST', body: JSON.stringify(body) })

export const appointmentsApi = {
  slots: (weekStart?: string) =>
    apiFetch<AppointmentSlots>(`/api/appointment-slots${weekStart ? `?weekStart=${weekStart}` : ''}`),
  /** studentId: danışman öğrenci detayında yalnızca o öğrencinin randevularını ister (yetki sunucuda). */
  list: (view: AppointmentView, page = 1, pageSize = 20, studentId?: number) =>
    apiFetch<AppointmentPage>(
      `/api/appointments?view=${view}&page=${page}&pageSize=${pageSize}${studentId === undefined ? '' : `&studentId=${studentId}`}`,
    ),
  create: (request: CreateAppointmentRequest) =>
    apiFetch<Appointment>('/api/appointments', { method: 'POST', body: JSON.stringify(request) }),
  approve: (id: number) => post(id, 'approve'),
  reject: (id: number, note: string | null) => post(id, 'reject', { note }),
  propose: (id: number, request: ProposeAppointmentRequest) => post(id, 'propose', request),
  accept: (id: number) => post(id, 'accept'),
  cancel: (id: number, note: string | null) => post(id, 'cancel', { note }),
  complete: (id: number) => post(id, 'complete'),
  noShow: (id: number) => post(id, 'no-show'),
}

export const availabilityApi = {
  mine: () => apiFetch<AvailabilityResponse>('/api/availability/me'),
  replace: (windows: AvailabilityWindow[]) =>
    apiFetch<AvailabilityResponse>('/api/availability/me', { method: 'PUT', body: JSON.stringify({ windows }) }),
}
