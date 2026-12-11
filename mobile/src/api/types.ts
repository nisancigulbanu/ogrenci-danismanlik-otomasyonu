// Backend'in OpenAPI tanımından üretilen tiplere kısa adlar.
// schema.d.ts elle düzenlenmez; backend değişince: `npm run api:types` (backend çalışırken).
import type { components } from './schema'

type Schemas = components['schemas']

export type AuthResponse = Schemas['AuthResponse']
export type UserInfo = Schemas['UserInfo']
export type LoginRequest = Schemas['LoginRequest']
export type KvkkNotice = Schemas['KvkkNotice']
export type KvkkDocuments = Schemas['KvkkDocuments']
export type KvkkDocument = Schemas['KvkkDocument']

export type Role = 'Student' | 'Advisor' | 'DepartmentAdmin' | 'SystemAdmin'

export type MeetingType = Schemas['MeetingType']
export type MeetingTopic = Schemas['MeetingTopic']
export type StudentStatus = Schemas['StudentStatus']
export type EducationType = Schemas['EducationType']
export type AssignmentSource = Schemas['AssignmentSource']

export type StudentDashboard = Schemas['StudentDashboard']
export type StudentAcademicSummary = Schemas['StudentAcademicSummary']
export type StudentDashboardAppointment = Schemas['StudentDashboardAppointment']
export type SharedNote = Schemas['SharedNoteSummary']
export type SharedNoteList = Schemas['SharedNoteList']

export type DayOfWeek = Schemas['DayOfWeek']
export type AppointmentSlots = Schemas['AppointmentSlots']
export type AppointmentSlot = Schemas['SlotItem']
export type AppointmentAdvisorInfo = Schemas['AppointmentAdvisorInfo']
export type Appointment = Schemas['AppointmentItem']
export type AppointmentPage = Schemas['PagedResultOfAppointmentItem']
export type AppointmentView = Schemas['AppointmentView']
export type CreateAppointmentRequest = Schemas['CreateAppointmentRequest']

export type DocumentItem = Schemas['DocumentItem']
export type DocumentList = Schemas['DocumentList']
export type DocumentType = Schemas['DocumentType']
export type DocumentView = Schemas['DocumentView']
export type DocumentScope = Schemas['DocumentScope']
export type DocumentCategoryState = Schemas['DocumentCategoryState']
export type CategorySubmissionStatus = Schemas['CategorySubmissionStatus']
export type DocumentCategoryItem = Schemas['DocumentCategoryItem']
export type DocumentCategoryDetail = Schemas['DocumentCategoryDetail']
export type DocumentCategoryStudentItem = Schemas['DocumentCategoryStudentItem']
export type DocumentCategoryRequest = Schemas['DocumentCategoryRequest']
export type CategoryStudentOption = Schemas['CategoryStudentOption']
export type StudentDocumentCategory = Schemas['StudentDocumentCategory']

export type NotificationItem = Schemas['NotificationItem']
export type NotificationList = Schemas['NotificationList']
export type NotificationSummary = Schemas['NotificationSummary']

export type AlertType = Schemas['AlertType']
export type DepartmentSettings = Schemas['DepartmentSettingsDto']
export type DepartmentSettingsRequest = Schemas['DepartmentSettingsRequest']
export type DepartmentSettingsUpdateResult = Schemas['DepartmentSettingsUpdateResult']
export type AdvisorDashboard = Schemas['AdvisorDashboard']
export type DashboardStudent = Schemas['DashboardStudent']
export type DashboardAlertGroup = Schemas['DashboardAlertGroup']
export type PlannedMeeting = Schemas['PlannedMeeting']
export type DashboardAppointment = Schemas['DashboardAppointment']

export type StudentListItem = Schemas['StudentListItem']
export type StudentPage = Schemas['PagedResultOfStudentListItem']
export type StudentDetail = Schemas['StudentDetail']
export type TermResult = Schemas['TermResultItem']
export type StudentFilterCatalog = Schemas['StudentFilterCatalogResponse']
export type FilterField = Schemas['FilterFieldInfo']

export type InfoFormFields = Schemas['InfoFormFields']
export type InfoFormRequest = Schemas['InfoFormRequest']
export type InfoFormResponse = Schemas['InfoFormResponse']
export type InfoFormDraftRequest = Schemas['InfoFormDraftRequest']
export type InfoFormStatus = Schemas['InfoFormStatus']
export type InfoFormCompletion = Schemas['InfoFormCompletionResult']
export type MissingField = Schemas['MissingField']
export type ParentInfo = Schemas['ParentInfo']
export type ScholarshipItem = Schemas['ScholarshipItem']
export type PhotoInfo = Schemas['PhotoInfo']
export type ScholarshipScore = Schemas['ScholarshipScore']
export type ScholarshipRequest = Schemas['ScholarshipRequest']
export type ScholarshipType = Schemas['ScholarshipType']
export type ProvinceItem = Schemas['ProvinceItem']
export type BloodType = NonNullable<Schemas['BloodType']>
export type StudentHousing = NonNullable<Schemas['StudentHousing']>
export type ParentsRelationship = NonNullable<Schemas['ParentsRelationship']>
export type FamilyHome = NonNullable<Schemas['FamilyHome']>
export type EducationLevel = NonNullable<Schemas['EducationLevel']>
export type StudentEmployment = NonNullable<Schemas['StudentEmployment']>

export type MeetingNote = Schemas['MeetingNoteItem']
export type MeetingNoteList = Schemas['MeetingNoteList']
export type MeetingNoteRequest = Schemas['MeetingNoteRequest']

export type StudentAlerts = Schemas['StudentAlerts']
export type StudentAlert = Schemas['StudentAlertItem']

export type ProposeAppointmentRequest = Schemas['ProposeAppointmentRequest']
export type DocumentStatus = Schemas['DocumentStatus']

// Mail (8.7): danışman öğrenci detayından tek öğrenciye yazar; şablon yönetimi ve toplu gönderim web'de
export type EmailStatusInfo = Schemas['EmailStatusInfo']
export type EmailTemplateItem = Schemas['EmailTemplateItem']
export type EmailComposeRequest = Schemas['EmailComposeRequest']
export type EmailPreview = Schemas['EmailPreview']
export type EmailBatchItem = Schemas['EmailBatchItem']
export type StudentEmailItem = Schemas['StudentEmailItem']
export type StudentEmailPage = Schemas['PagedResultOfStudentEmailItem']
export type EmailAddressChoice = Schemas['EmailAddressChoice']
export type EmailStatus = Schemas['EmailStatus']
export type EmailAddressSource = Schemas['EmailAddressSource']
export type EmailRecipientsRequest = Schemas['EmailRecipientsRequest']
export type EmailRecipientList = Schemas['EmailRecipientList']
// Öğrenciden danışmana mail (8.8)
export type AdvisorEmailRequest = Schemas['AdvisorEmailRequest']
export type SentToAdvisorItem = Schemas['SentToAdvisorItem']
export type MyAdvisorEmails = Schemas['MyAdvisorEmails']
