/* Testlerde kullanılan örnek API yanıtları (sahte veri; gerçek öğrenci verisi kullanılmaz). */
import type {
  Appointment,
  AppointmentSlots,
  DocumentItem,
  DocumentList,
  NotificationItem,
  NotificationList,
  StudentDashboard,
} from '../api/types'
import { ok, type MockResult } from './utils'

export const advisorInfo = {
  title: 'Dr. Öğr. Üyesi',
  firstName: 'Ayşe',
  lastName: 'Kaya',
  email: 'ayse.kaya@ornek.edu.tr',
  departmentName: 'Bilgisayar Mühendisliği',
  facultyName: 'Teknoloji Fakültesi',
}

export function dashboard(overrides: Partial<StudentDashboard> = {}): StudentDashboard {
  return {
    today: '2026-11-20',
    firstName: 'Mehmet',
    advisor: advisorInfo,
    academic: {
      classYear: 3,
      gpa: 1.95,
      lastTermGpa: 2.4,
      totalEcts: 120,
      graduationEcts: 240,
      currentTermLabel: '2026-2027 Güz',
      currentTermEcts: 30,
      currentCourses: [
        { code: 'BIL301', name: 'Veri Yapıları', ects: 6, isRepeat: false, absenceCount: 3, absenceLimit: 4, absenceNearLimit: true },
        { code: 'MAT201', name: 'Diferansiyel Denklemler', ects: 5, isRepeat: true, absenceCount: 1, absenceLimit: 4, absenceNearLimit: false },
      ],
      hasCurriculum: true,
      mandatoryCount: 40,
      mandatoryPassed: 22,
      missingMandatoryCount: 18,
      overdueMandatoryCount: 0,
      obisLastSyncedAt: '2026-11-20T00:30:00Z',
    },
    nextAppointment: { id: 7, date: '2026-11-25', startTime: '14:00:00', meetingType: 'InPerson', topic: 'CourseSelection' },
    upcomingCount: 1,
    proposals: [],
    proposedCount: 0,
    pendingRequestCount: 0,
    documentCorrectionCount: 0,
    documentPendingCount: 0,
    sharedNotes: [],
    sharedNoteCount: 0,
    ...overrides,
  }
}

export function appointment(overrides: Partial<Appointment> = {}): Appointment {
  return {
    id: 1,
    studentId: 1,
    studentNumber: '220201034',
    studentFirstName: 'Mehmet',
    studentLastName: 'Yılmaz',
    advisorName: 'Dr. Öğr. Üyesi Ayşe Kaya',
    date: '2026-11-25',
    startTime: '14:00:00',
    endTime: '14:20:00',
    requestedDate: '2026-11-25',
    requestedStartTime: '14:00:00',
    timeChanged: false,
    meetingType: 'InPerson',
    topic: 'CourseSelection',
    description: null,
    responseNote: null,
    status: 'Pending',
    effectiveStatus: 'Pending',
    cancelledByRole: null,
    createdAt: '2026-11-20T09:00:00Z',
    respondedAt: null,
    canApprove: false,
    canReject: false,
    canPropose: false,
    canAccept: false,
    canCancel: true,
    canMarkOutcome: false,
    ...overrides,
  }
}

export function page<T>(items: T[], extra: object = {}, pageNumber = 1, pageSize = 10, totalCount = items.length) {
  return { items, totalCount, page: pageNumber, pageSize, ...extra }
}

export function slots(overrides: Partial<AppointmentSlots> = {}): AppointmentSlots {
  return {
    weekStart: '2026-11-23',
    firstWeekStart: '2026-11-23',
    lastWeekStart: '2026-12-14',
    slotMinutes: 20,
    advisor: advisorInfo,
    slots: [
      { date: '2026-11-23', startTime: '10:00:00', endTime: '10:20:00', state: 'Taken' },
      { date: '2026-11-23', startTime: '10:20:00', endTime: '10:40:00', state: 'Available' },
      { date: '2026-11-25', startTime: '14:00:00', endTime: '14:20:00', state: 'Available' },
    ],
    openRequestCount: 0,
    maxOpenRequests: 3,
    canRequest: true,
    ...overrides,
  }
}

export function documentItem(overrides: Partial<DocumentItem> = {}): DocumentItem {
  return {
    id: 5,
    studentId: 1,
    studentNumber: '220201034',
    studentFirstName: 'Mehmet',
    studentLastName: 'Yılmaz',
    type: 'Internship',
    description: null,
    fileName: 'staj-kabul.pdf',
    contentType: 'application/pdf',
    sizeBytes: 250_000,
    uploadedAt: '2026-11-18T10:00:00Z',
    status: 'Pending',
    effectiveStatus: 'Pending',
    reviewNote: null,
    reviewedByName: null,
    reviewedAt: null,
    replacesDocumentId: null,
    replacesFileName: null,
    replacedByDocumentId: null,
    canReview: false,
    canDelete: true,
    canReplace: false,
    ...overrides,
  }
}

export function documentList(items: DocumentItem[], overrides: Partial<DocumentList> = {}): DocumentList {
  return { ...page(items), canUpload: true, pendingCount: 0, maxPending: 5, ...overrides } as DocumentList
}

export function notification(overrides: Partial<NotificationItem> = {}): NotificationItem {
  return {
    id: 1,
    type: 'AppointmentProposed',
    title: 'Danışmanınız başka saat önerdi',
    body: '25 Kas 2026, 14:00 için yeni saat önerildi.',
    link: '/randevularim',
    createdAt: '2026-11-20T09:00:00Z',
    updatedAt: '2026-11-20T09:00:00Z',
    isRead: false,
    ...overrides,
  } as NotificationItem
}

export function notificationList(items: NotificationItem[], unreadCount = items.filter((i) => !i.isRead).length): NotificationList {
  return { ...page(items, {}, 1, 20), unreadCount } as NotificationList
}

/** Öğrenci sekmeleri açılınca yapılan istekler: ana sayfa ve bildirim rozeti. */
export const studentHomeHandlers: Record<string, () => MockResult> = {
  'GET /api/student/dashboard': () => ok(dashboard()),
  'GET /api/notifications/summary': () => ok({ unreadCount: 0, pendingAppointmentCount: 0, pendingDocumentCount: 0 }),
}
