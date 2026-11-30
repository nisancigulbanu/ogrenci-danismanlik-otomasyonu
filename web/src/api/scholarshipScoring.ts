import { apiFetch } from './client'
import type { ScholarshipScore, ScholarshipScoringConfig, ScholarshipScoringSettingsResponse } from './types'

/** Burs (yemek bursu) puanlaması (5.7). Puan yalnızca danışman ve bölüm başkanı içindir. */
export const scholarshipScoringApi = {
  score: (studentId: number) => apiFetch<ScholarshipScore>(`/api/students/${studentId}/scholarship-score`),
  settings: () => apiFetch<ScholarshipScoringSettingsResponse>('/api/settings/scholarship-scoring'),
  updateSettings: (settings: ScholarshipScoringConfig) =>
    apiFetch<ScholarshipScoringSettingsResponse>('/api/settings/scholarship-scoring', { method: 'PUT', body: JSON.stringify(settings) }),
}
