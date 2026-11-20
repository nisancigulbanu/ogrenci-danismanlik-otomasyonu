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

export type MeetingNote = Schemas['MeetingNoteItem']
export type MeetingNoteList = Schemas['MeetingNoteList']
export type MeetingNoteRequest = Schemas['MeetingNoteRequest']
export type MeetingType = Schemas['MeetingType']
export type MeetingTopic = Schemas['MeetingTopic']

export type AssignmentStudent = Schemas['AssignmentStudentItem']
export type AssignmentStudentList = Schemas['AssignmentStudentList']
export type AssignmentSummary = Schemas['AssignmentSummary']
export type AssignmentState = Schemas['AssignmentState']
export type AssignmentSource = Schemas['AssignmentSource']
export type AssignAdvisorRequest = Schemas['AssignAdvisorRequest']
export type AssignAdvisorResult = Schemas['AssignAdvisorResult']
export type AssignmentHistory = Schemas['AssignmentHistory']
export type AdvisorListItem = Schemas['AdvisorListItem']
export type AdvisorPage = Schemas['PagedResultOfAdvisorListItem']

export type StudentAlerts = Schemas['StudentAlerts']
export type StudentAlert = Schemas['StudentAlertItem']
export type AlertType = Schemas['AlertType']
export type AlertSettings = Schemas['AlertSettings']
export type AlertSettingsRequest = Schemas['AlertSettingsRequest']
export type AlertSettingsUpdateResult = Schemas['AlertSettingsUpdateResult']

export type CurriculumDetail = Schemas['CurriculumDetail']
export type CurriculumCourseItem = Schemas['CurriculumCourseItem']
export type CurriculumRequest = Schemas['CurriculumRequest']
export type CurriculumCourseRequest = Schemas['CurriculumCourseRequest']
export type CurriculumCourseUpdateRequest = Schemas['CurriculumCourseUpdateRequest']
export type CourseSearchItem = Schemas['CourseSearchItem']
export type CurriculumProgress = Schemas['CurriculumProgress']
export type MissingCourse = Schemas['MissingCourse']
export type MissingCourseStatus = Schemas['MissingCourseStatus']

export type Role = 'Student' | 'Advisor' | 'DepartmentAdmin' | 'SystemAdmin'

export type AdvisorDashboard = Schemas['AdvisorDashboard']
export type DashboardStudent = Schemas['DashboardStudent']
export type DashboardAlertGroup = Schemas['DashboardAlertGroup']
export type PlannedMeeting = Schemas['PlannedMeeting']
