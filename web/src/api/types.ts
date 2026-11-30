// Backend'in OpenAPI tanımından üretilen tiplere kısa adlar.
// schema.d.ts elle düzenlenmez; backend değişince: `npm run api:types` (backend çalışırken).
import type { components } from './schema'

type Schemas = components['schemas']

export type AuthResponse = Schemas['AuthResponse']
export type UserInfo = Schemas['UserInfo']
export type LoginRequest = Schemas['LoginRequest']
export type SwitchRoleRequest = Schemas['SwitchRoleRequest']
export type KvkkNotice = Schemas['KvkkNotice']
export type CurrentTerm = Schemas['CurrentTerm']

export type StudentListItem = Schemas['StudentListItem']
export type StudentPage = Schemas['PagedResultOfStudentListItem']
export type StudentDetail = Schemas['StudentDetail']
export type StudentStatus = Schemas['StudentStatus']
export type EducationType = Schemas['EducationType']
export type CurrentCourse = Schemas['CurrentCourseItem']
export type TermResult = Schemas['TermResultItem']
export type Transcript = Schemas['Transcript']

export type InfoFormFields = Schemas['InfoFormFields']
export type InfoFormRequest = Schemas['InfoFormRequest']
export type InfoFormResponse = Schemas['InfoFormResponse']
export type ParentInfo = Schemas['ParentInfo']
export type ScholarshipItem = Schemas['ScholarshipItem']
export type PhotoInfo = Schemas['PhotoInfo']
export type ScholarshipScore = Schemas['ScholarshipScore']
export type ScoreCategory = Schemas['ScoreCategory']
export type ScholarshipScoringConfig = Schemas['ScholarshipScoringConfig']
export type ScholarshipScoringSettingsResponse = Schemas['ScholarshipScoringSettingsResponse']
export type ScholarshipRequest = Schemas['ScholarshipRequest']
export type ScholarshipType = Schemas['ScholarshipType']
export type ProvinceItem = Schemas['ProvinceItem']
export type Gender = NonNullable<Schemas['Gender']>
export type MaritalStatus = NonNullable<Schemas['MaritalStatus']>
export type BloodType = NonNullable<Schemas['BloodType']>
export type StudentHousing = NonNullable<Schemas['StudentHousing']>
export type ParentsRelationship = NonNullable<Schemas['ParentsRelationship']>
export type FamilyHome = NonNullable<Schemas['FamilyHome']>
export type EducationLevel = NonNullable<Schemas['EducationLevel']>
export type EmploymentStatus = NonNullable<Schemas['EmploymentStatus']>
export type StudentEmployment = NonNullable<Schemas['StudentEmployment']>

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
export type DashboardAppointment = Schemas['DashboardAppointment']

export type StudentDashboard = Schemas['StudentDashboard']
export type StudentAcademicSummary = Schemas['StudentAcademicSummary']
export type StudentCourseSummary = Schemas['StudentCourseSummary']
export type StudentDashboardAppointment = Schemas['StudentDashboardAppointment']
export type SharedNote = Schemas['SharedNoteSummary']
export type SharedNoteList = Schemas['SharedNoteList']

export type AvailabilityWindow = Schemas['AvailabilityWindow']
export type AvailabilityResponse = Schemas['AvailabilityResponse']
export type DayOfWeek = Schemas['DayOfWeek']
export type AppointmentSlots = Schemas['AppointmentSlots']
export type AppointmentSlot = Schemas['SlotItem']
export type SlotState = Schemas['SlotState']
export type AppointmentAdvisorInfo = Schemas['AppointmentAdvisorInfo']
export type Appointment = Schemas['AppointmentItem']
export type AppointmentPage = Schemas['PagedResultOfAppointmentItem']
export type AppointmentStatus = Schemas['AppointmentStatus']
export type EffectiveAppointmentStatus = Schemas['EffectiveAppointmentStatus']
export type AppointmentView = Schemas['AppointmentView']
export type CreateAppointmentRequest = Schemas['CreateAppointmentRequest']
export type ProposeAppointmentRequest = Schemas['ProposeAppointmentRequest']

export type DocumentItem = Schemas['DocumentItem']
export type DocumentList = Schemas['DocumentList']
export type DocumentType = Schemas['DocumentType']
export type DocumentStatus = Schemas['DocumentStatus']
export type EffectiveDocumentStatus = Schemas['EffectiveDocumentStatus']
export type DocumentView = Schemas['DocumentView']

export type NotificationItem = Schemas['NotificationItem']
export type NotificationList = Schemas['NotificationList']
export type NotificationSummary = Schemas['NotificationSummary']
export type NotificationType = Schemas['NotificationType']

export type SyncStatus = Schemas['SyncStatus']
export type SyncRunItem = Schemas['SyncRunItem']
export type SyncRunPage = Schemas['PagedResultOfSyncRunItem']
export type SyncTrigger = Schemas['SyncTrigger']
