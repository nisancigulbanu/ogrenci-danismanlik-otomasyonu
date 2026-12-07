import { apiFetch } from './client'
import type { EmailBatchItem, EmailComposeRequest, EmailPreview, EmailStatusInfo, EmailTemplateItem, StudentEmailPage } from './types'

/** Mail (8.7). Mobilde yalnızca seçilen öğrenciye (studentIds) yazılır; filtreli toplu gönderim web'dedir. */
export const emailsApi = {
  status: () => apiFetch<EmailStatusInfo>('/api/emails/status'),
  templates: () => apiFetch<EmailTemplateItem[]>('/api/email-templates'),
  preview: (request: EmailComposeRequest) =>
    apiFetch<EmailPreview>('/api/emails/preview', { method: 'POST', body: JSON.stringify(request) }),
  send: (request: EmailComposeRequest) => apiFetch<EmailBatchItem>('/api/emails', { method: 'POST', body: JSON.stringify(request) }),
  forStudent: (studentId: number, page = 1, pageSize = 5) =>
    apiFetch<StudentEmailPage>(`/api/students/${studentId}/emails?page=${page}&pageSize=${pageSize}`),
}
