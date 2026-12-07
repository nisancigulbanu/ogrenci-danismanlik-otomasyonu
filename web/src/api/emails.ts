import { apiFetch } from './client'
import { toQueryParams, type StudentListParams } from './students'
import type {
  AdvisorEmailRequest,
  EmailBatchDetail,
  EmailBatchItem,
  EmailBatchPage,
  EmailComposeRequest,
  EmailAddressChoice,
  EmailPreview,
  EmailRecipientList,
  EmailStatusInfo,
  EmailTemplateItem,
  EmailTemplateRequest,
  MyAdvisorEmails,
  SentToAdvisorItem,
  StudentEmailPage,
} from './types'

/**
 * Alıcılar (8.7): ya seçilen öğrenciler (studentIds) ya da öğrenci listesinin filtreleri. Filtreler listeyle aynı sorgu
 * parametreleriyle gönderilir (sayfalama yok); studentIds verilirse filtreler kullanılmaz.
 */
export type EmailRecipients = { studentIds: number[] } | { filters: StudentListParams }

function target(path: string, recipients: EmailRecipients): { url: string; studentIds: number[] | null } {
  if ('studentIds' in recipients) return { url: path, studentIds: recipients.studentIds }
  const { page: _page, pageSize: _pageSize, ...filters } = recipients.filters
  const query = toQueryParams(filters).toString()
  return { url: query ? `${path}?${query}` : path, studentIds: null }
}

export type EmailContent = Omit<EmailComposeRequest, 'studentIds'>

export const emailsApi = {
  status: () => apiFetch<EmailStatusInfo>('/api/emails/status'),
  /** Alıcılar ve gidecekleri adresler (8.8); manualAddress yalnızca tek öğrencide. */
  recipients: (recipients: EmailRecipients, addressChoice: EmailAddressChoice, manualAddress: string | null = null) => {
    const { url, studentIds } = target('/api/emails/recipients', recipients)
    return apiFetch<EmailRecipientList>(url, { method: 'POST', body: JSON.stringify({ studentIds, addressChoice, manualAddress }) })
  },
  preview: (recipients: EmailRecipients, content: EmailContent) => {
    const { url, studentIds } = target('/api/emails/preview', recipients)
    return apiFetch<EmailPreview>(url, { method: 'POST', body: JSON.stringify({ ...content, studentIds }) })
  },
  send: (recipients: EmailRecipients, content: EmailContent) => {
    const { url, studentIds } = target('/api/emails', recipients)
    return apiFetch<EmailBatchItem>(url, { method: 'POST', body: JSON.stringify({ ...content, studentIds }) })
  },
  list: (page = 1, pageSize = 20) => apiFetch<EmailBatchPage>(`/api/emails?page=${page}&pageSize=${pageSize}`),
  get: (id: number) => apiFetch<EmailBatchDetail>(`/api/emails/${id}`),
  forStudent: (studentId: number, page = 1, pageSize = 10) =>
    apiFetch<StudentEmailPage>(`/api/students/${studentId}/emails?page=${page}&pageSize=${pageSize}`),
  /** Öğrencinin danışmanına yazdıkları (8.8): açık mı, danışman, sınırlar ve son mailler. */
  toAdvisor: () => apiFetch<MyAdvisorEmails>('/api/emails/to-advisor'),
  sendToAdvisor: (request: AdvisorEmailRequest) =>
    apiFetch<SentToAdvisorItem>('/api/emails/to-advisor', { method: 'POST', body: JSON.stringify(request) }),
}

export const emailTemplatesApi = {
  list: () => apiFetch<EmailTemplateItem[]>('/api/email-templates'),
  create: (request: EmailTemplateRequest) =>
    apiFetch<EmailTemplateItem>('/api/email-templates', { method: 'POST', body: JSON.stringify(request) }),
  update: (id: number, request: EmailTemplateRequest) =>
    apiFetch<EmailTemplateItem>(`/api/email-templates/${id}`, { method: 'PUT', body: JSON.stringify(request) }),
  remove: (id: number) => apiFetch<void>(`/api/email-templates/${id}`, { method: 'DELETE' }),
}
