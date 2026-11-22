import { apiFetch } from './client'
import type { NotificationList, NotificationSummary } from './types'

export const notificationsApi = {
  summary: () => apiFetch<NotificationSummary>('/api/notifications/summary'),
  list: (unreadOnly = false, page = 1, pageSize = 20) =>
    apiFetch<NotificationList>(`/api/notifications?unreadOnly=${unreadOnly}&page=${page}&pageSize=${pageSize}`),
  markRead: (id: number) => apiFetch<void>(`/api/notifications/${id}/read`, { method: 'POST' }),
  markAllRead: () => apiFetch<void>('/api/notifications/read-all', { method: 'POST' }),
}
