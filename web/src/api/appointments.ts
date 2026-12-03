import { apiFetch } from './client'
import type {
  Appointment,
  AppointmentPage,
  AppointmentSlots,
  AppointmentView,
  AvailabilityImpact,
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
  /**
   * studentId: danışman öğrenci detayında yalnızca o öğrencinin randevularını ister (yetki sunucuda).
   * range: randevu tarihine göre süzme (YYYY-MM-DD, iki uç dahil); verilmeyen uç sınırsızdır.
   */
  list: (view: AppointmentView, page = 1, pageSize = 20, studentId?: number, range: { from?: string; to?: string } = {}) => {
    const params = new URLSearchParams({ view, page: String(page), pageSize: String(pageSize) })
    if (studentId !== undefined) params.set('studentId', String(studentId))
    if (range.from) params.set('from', range.from)
    if (range.to) params.set('to', range.to)
    return apiFetch<AppointmentPage>(`/api/appointments?${params.toString()}`)
  },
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
  /** Kaydetmeden önce: müsaitlik bu aralıklarla değişirse dışarıda kalacak randevular. */
  impact: (windows: AvailabilityWindow[]) =>
    apiFetch<AvailabilityImpact>('/api/availability/me/impact', { method: 'POST', body: JSON.stringify({ windows }) }),
  replace: (windows: AvailabilityWindow[]) =>
    apiFetch<AvailabilityResponse>('/api/availability/me', { method: 'PUT', body: JSON.stringify({ windows }) }),
}
