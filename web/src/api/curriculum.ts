import { apiFetch } from './client'
import type {
  CourseSearchItem,
  CurriculumCourseItem,
  CurriculumCourseRequest,
  CurriculumCourseUpdateRequest,
  CurriculumDetail,
  CurriculumProgress,
  CurriculumRequest,
} from './types'

/** Müfredat (yönetim: yalnızca bölüm yetkilisi) ve öğrencinin eksik dersleri (danışman ve öğrenci). Yetki kontrolü sunucudadır. */
export const curriculumApi = {
  get: () => apiFetch<CurriculumDetail>('/api/curriculum'),
  save: (request: CurriculumRequest) => apiFetch<CurriculumDetail>('/api/curriculum', { method: 'PUT', body: JSON.stringify(request) }),
  addCourse: (request: CurriculumCourseRequest) =>
    apiFetch<CurriculumCourseItem>('/api/curriculum/courses', { method: 'POST', body: JSON.stringify(request) }),
  updateCourse: (id: number, request: CurriculumCourseUpdateRequest) =>
    apiFetch<CurriculumCourseItem>(`/api/curriculum/courses/${id}`, { method: 'PUT', body: JSON.stringify(request) }),
  removeCourse: (id: number) => apiFetch<void>(`/api/curriculum/courses/${id}`, { method: 'DELETE' }),
  searchCourses: (search: string) => apiFetch<CourseSearchItem[]>(`/api/courses?search=${encodeURIComponent(search)}`),
  progress: (studentId: number) => apiFetch<CurriculumProgress>(`/api/students/${studentId}/curriculum-progress`),
}
