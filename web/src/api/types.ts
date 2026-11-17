// Backend'in OpenAPI tanımından üretilen tiplere kısa adlar.
// schema.d.ts elle düzenlenmez; backend değişince: `npm run api:types` (backend çalışırken).
import type { components } from './schema'

type Schemas = components['schemas']

export type AuthResponse = Schemas['AuthResponse']
export type UserInfo = Schemas['UserInfo']
export type LoginRequest = Schemas['LoginRequest']
export type ChangePasswordRequest = Schemas['ChangePasswordRequest']
export type KvkkNotice = Schemas['KvkkNotice']
export type CurrentTerm = Schemas['CurrentTerm']

export type StudentListItem = Schemas['StudentListItem']
export type StudentPage = Schemas['PagedResultOfStudentListItem']
export type StudentDetail = Schemas['StudentDetail']
export type StudentStatus = Schemas['StudentStatus']
export type CurrentCourse = Schemas['CurrentCourseItem']
export type TermResult = Schemas['TermResultItem']
export type Transcript = Schemas['Transcript']

export type Role = 'Student' | 'Advisor' | 'DepartmentAdmin' | 'SystemAdmin'
