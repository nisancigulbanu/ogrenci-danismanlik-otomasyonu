import { apiFetch } from './client'
import type { AdvisorDashboard } from './types'

/** Danışman paneli (yalnızca danışman; yetki kontrolü sunucudadır). */
export const dashboardApi = {
  advisor: () => apiFetch<AdvisorDashboard>('/api/advisor/dashboard'),
}
