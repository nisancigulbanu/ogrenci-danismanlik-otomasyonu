import { apiFetch } from './client'
import type {
  AdvisorEmailRequest,
  EmailBatchItem,
  EmailComposeRequest,
  EmailPreview,
  EmailRecipientList,
  EmailRecipientsRequest,
  EmailStatusInfo,
  EmailTemplateItem,
  MyAdvisorEmails,
  SentToAdvisorItem,
  StudentEmailPage,
} from './types'

/** Mail (8.7). Mobilde yalnızca seçilen öğrenciye (studentIds) yazılır; filtreli toplu gönderim web'dedir. */
export const emailsApi = {
  status: () => apiFetch<EmailStatusInfo>('/api/emails/status'),
  templates: () => apiFetch<EmailTemplateItem[]>('/api/email-templates'),
  /** Gidecek adresler (8.8); manualAddress yalnızca tek öğrencide. */
  recipients: (request: EmailRecipientsRequest) =>
    apiFetch<EmailRecipientList>('/api/emails/recipients', { method: 'POST', body: JSON.stringify(request) }),
  preview: (request: EmailComposeRequest) =>
    apiFetch<EmailPreview>('/api/emails/preview', { method: 'POST', body: JSON.stringify(request) }),
  send: (request: EmailComposeRequest) => apiFetch<EmailBatchItem>('/api/emails', { method: 'POST', body: JSON.stringify(request) }),
  forStudent: (studentId: number, page = 1, pageSize = 5) =>
    apiFetch<StudentEmailPage>(`/api/students/${studentId}/emails?page=${page}&pageSize=${pageSize}`),
  /** Öğrencinin danışmanına yazdıkları (8.8): açık mı, danışman, sınırlar ve son mailler. */
  toAdvisor: () => apiFetch<MyAdvisorEmails>('/api/emails/to-advisor'),
  sendToAdvisor: (request: AdvisorEmailRequest) =>
    apiFetch<SentToAdvisorItem>('/api/emails/to-advisor', { method: 'POST', body: JSON.stringify(request) }),
}
