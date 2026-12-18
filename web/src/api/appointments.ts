import { apiDownload, apiFetch } from './client'
import type {
  Appointment,
  AppointmentAcknowledgementItem,
  AppointmentPage,
  AppointmentSlots,
  AppointmentView,
  AvailabilityImpact,
  AvailabilityResponse,
  AvailabilityWindow,
  CreateAppointmentRequest,
  DepartmentAvailability,
  ProposeAppointmentRequest,
  TermSeason,
} from './types'

/** Durum değiştiren işlemler: approve, reject, propose, accept, cancel, complete, no-show */
const post = (id: number, action: string, body: object = {}) =>
  apiFetch<Appointment>(`/api/appointments/${id}/${action}`, { method: 'POST', body: JSON.stringify(body) })

export const appointmentsApi = {
  /** Öğrencinin "Okudum, anladım" demediği onay / saat değişikliği bildirimleri (Salı revizyonu, madde 3). */
  acknowledgements: () => apiFetch<AppointmentAcknowledgementItem[]>('/api/appointments/acknowledgements'),
  /** Kutuda görülen saat de gider: saat bu arada yeniden değiştiyse sunucu 409 döner. */
  acknowledge: (id: number, seen: { date: string; startTime: string }) =>
    apiFetch<void>(`/api/appointments/${id}/acknowledge`, {
      method: 'POST',
      body: JSON.stringify({ date: seen.date, startTime: seen.startTime }),
    }),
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

/** Müsaitlik dönemi (8.5): akademik yıl ve güz / bahar. Verilmezse sunucu güncel dönemi kullanır. */
export interface AvailabilityTerm {
  academicYear: string
  season: TermSeason
}

const termQuery = (term?: AvailabilityTerm) =>
  term ? `?${new URLSearchParams({ academicYear: term.academicYear, season: term.season }).toString()}` : ''

export const availabilityApi = {
  mine: (term?: AvailabilityTerm) => apiFetch<AvailabilityResponse>(`/api/availability/me${termQuery(term)}`),
  /** Kaydetmeden önce: dönemin müsaitliği bu aralıklarla değişirse dışarıda kalacak (o döneme düşen) randevular. */
  impact: (windows: AvailabilityWindow[], term: AvailabilityTerm) =>
    apiFetch<AvailabilityImpact>('/api/availability/me/impact', { method: 'POST', body: JSON.stringify({ windows, ...term }) }),
  replace: (windows: AvailabilityWindow[], term: AvailabilityTerm) =>
    apiFetch<AvailabilityResponse>('/api/availability/me', { method: 'PUT', body: JSON.stringify({ windows, ...term }) }),
}

/** Bölüm başkanına döneme göre danışman görüşme saatleri (8.5): ekran, Excel ve PDF. */
export const departmentAvailabilityApi = {
  get: (term?: AvailabilityTerm) => apiFetch<DepartmentAvailability>(`/api/department/availability${termQuery(term)}`),
  export: (format: 'xlsx' | 'pdf', term: AvailabilityTerm) =>
    apiDownload(`/api/department/availability/export?${new URLSearchParams({ format, ...term }).toString()}`),
}
