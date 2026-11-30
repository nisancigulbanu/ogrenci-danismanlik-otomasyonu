/* Testlerde kullanılan örnek API yanıtları (sahte veri; gerçek öğrenci verisi kullanılmaz). */
import { emptyForm } from './infoFormFixtures'
import { noFormScore } from './scoringFixtures'
import type {
  AdvisorDashboard,
  Appointment,
  CurriculumProgress,
  MeetingNote,
  StudentAlerts,
  StudentDetail,
  StudentListItem,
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
  // Ana sayfadaki bilgi formu kartı (5.4)
  'GET /api/student/info-form': () => ok(emptyForm(1, true)),
  'GET /api/notifications/summary': () => ok({ unreadCount: 0, pendingAppointmentCount: 0, pendingDocumentCount: 0 }),
}

// --- Danışman ekranları ---

export function advisorDashboard(overrides: Partial<AdvisorDashboard> = {}): AdvisorDashboard {
  return {
    advisorFirstName: 'Ayşe',
    today: '2026-11-20',
    studentCount: 24,
    minClassYear: 1,
    maxClassYear: 4,
    attentionCount: 2,
    attentionAlertTypes: ['LowGpa', 'AbsenceNearLimit'],
    followUpCount: 3,
    overdueFollowUpCount: 1,
    attentionStudents: [
      {
        id: 1,
        studentNumber: '220201034',
        firstName: 'Mehmet',
        lastName: 'Yılmaz',
        classYear: 4,
        lastMeetingDate: '2026-10-18',
        requiresFollowUp: true,
        alerts: [
          { type: 'LowGpa', count: 1, undiscussedCount: 1, gpa: 1.95, maxAttempt: null, missingCount: null },
          { type: 'AbsenceNearLimit', count: 1, undiscussedCount: 0, gpa: null, maxAttempt: null, missingCount: null },
        ],
      },
    ],
    plannedCount: 1,
    plannedMeetings: [
      {
        studentId: 1,
        studentNumber: '220201034',
        firstName: 'Mehmet',
        lastName: 'Yılmaz',
        nextMeetingDate: '2026-11-18',
        isOverdue: true,
        topic: 'AcademicStatus',
      },
    ],
    pendingRequestCount: 1,
    oldestPendingCreatedAt: '2026-11-19T09:00:00Z',
    pendingRequests: [
      {
        id: 11,
        studentId: 2,
        studentNumber: '220201050',
        firstName: 'Zeynep',
        lastName: 'Demir',
        date: '2026-11-25',
        startTime: '14:00:00',
        meetingType: 'Online',
        topic: 'Career',
        createdAt: '2026-11-19T09:00:00Z',
      },
    ],
    upcomingCount: 1,
    nextSevenDaysCount: 1,
    upcomingAppointments: [
      {
        id: 12,
        studentId: 1,
        studentNumber: '220201034',
        firstName: 'Mehmet',
        lastName: 'Yılmaz',
        date: '2026-11-23',
        startTime: '10:40:00',
        meetingType: 'InPerson',
        topic: 'AcademicStatus',
        createdAt: '2026-11-10T09:00:00Z',
      },
    ],
    ...overrides,
  }
}

export function studentListItem(overrides: Partial<StudentListItem> = {}): StudentListItem {
  return {
    id: 1,
    studentNumber: '220201034',
    firstName: 'Mehmet',
    lastName: 'Yılmaz',
    classYear: 4,
    status: 'Active',
    isActive: true,
    canGraduate: false,
    gpa: 1.95,
    totalEcts: 223,
    advisorName: 'Dr. Öğr. Üyesi Ayşe Kaya',
    lastMeetingDate: '2026-10-18',
    requiresAttention: true,
    gpaAtRisk: true,
    graduationEcts: 240,
    ...overrides,
  }
}

export function studentDetail(overrides: Partial<StudentDetail> = {}): StudentDetail {
  return {
    id: 1,
    studentNumber: '220201034',
    firstName: 'Mehmet',
    lastName: 'Yılmaz',
    departmentName: 'Bilgisayar Mühendisliği',
    facultyName: 'Mühendislik Fakültesi',
    classYear: 4,
    status: 'Active',
    isActive: true,
    email: 'mehmet.yilmaz@ornek.edu.tr',
    enrolledOn: '2022-09-01',
    educationType: 'Day',
    canGraduate: false,
    hasDisciplinaryPenalty: false,
    exceedsNormalDuration: false,
    gpa: 1.95,
    lastTermGpa: 2.4,
    gpaRiskThreshold: 2,
    totalEcts: 223,
    graduationEcts: 240,
    currentTermEcts: 6,
    currentTermLabel: '2026 Güz',
    termResults: [
      { academicYear: '2025-2026', season: 'Spring', label: '2025-2026 Bahar', termGpa: 1.87, ectsEarned: 24 },
      { academicYear: '2025-2026', season: 'Fall', label: '2025-2026 Güz', termGpa: 2.4, ectsEarned: 30 },
    ],
    currentCourses: [
      {
        code: 'BM401',
        name: 'Bitirme Projesi I',
        ects: 6,
        attemptNumber: 2,
        isRepeat: true,
        absenceCount: 3,
        absenceLimit: 4,
        letterGrade: null,
        absenceNearLimit: true,
      },
    ],
    advisor: null,
    obisLastSyncedAt: '2026-11-20T00:30:00Z',
    ...overrides,
  } as StudentDetail
}

export function curriculumProgress(overrides: Partial<CurriculumProgress> = {}): CurriculumProgress {
  return {
    hasCurriculum: true,
    curriculumName: 'BM 2022',
    graduationEcts: 240,
    totalEcts: 223,
    mandatoryCount: 41,
    mandatoryPassed: 39,
    currentSemester: 7,
    missing: [
      { code: 'BM305', name: 'Veritabanı Yönetimi', ects: 6, semester: 5, status: 'Failed', isOverdue: true, isOfferedThisTerm: true },
      { code: 'BM402', name: 'Bitirme Projesi II', ects: 6, semester: 8, status: 'NotTaken', isOverdue: false, isOfferedThisTerm: false },
    ],
    ...overrides,
  }
}

export function studentAlerts(overrides: Partial<StudentAlerts> = {}): StudentAlerts {
  return {
    items: [
      {
        id: 21,
        type: 'LowGpa',
        courseCode: null,
        courseName: null,
        gpa: 1.95,
        absenceCount: null,
        absenceLimit: null,
        attemptNumber: null,
        createdAt: '2026-11-01T00:00:00Z',
        discussedAt: null,
        discussedMeetingDate: null,
        missingCourseCodes: null,
      },
      {
        id: 22,
        type: 'AbsenceNearLimit',
        courseCode: 'BM401',
        courseName: 'Bitirme Projesi I',
        gpa: null,
        absenceCount: 3,
        absenceLimit: 4,
        attemptNumber: null,
        createdAt: '2026-11-01T00:00:00Z',
        discussedAt: '2026-11-05T10:00:00Z',
        discussedMeetingDate: '2026-11-05',
        missingCourseCodes: null,
      },
    ],
    followUp: null,
    gpaThreshold: 2,
    ...overrides,
  } as StudentAlerts
}

export function meetingNote(overrides: Partial<MeetingNote> = {}): MeetingNote {
  return {
    id: 31,
    studentId: 1,
    meetingDate: '2026-10-18',
    meetingType: 'InPerson',
    topic: 'AcademicStatus',
    summary: 'GANO 2.00 altına düştüğü için çalışma planı konuşuldu.',
    decision: 'Haftalık çalışma planı hazırlanacak.',
    nextStep: null,
    isSharedWithStudent: true,
    requiresFollowUp: true,
    nextMeetingDate: '2026-11-18',
    advisorName: 'Dr. Öğr. Üyesi Ayşe Kaya',
    isByFormerAdvisor: false,
    createdAt: '2026-10-18T12:00:00Z',
    updatedAt: null,
    canEdit: true,
    canDelete: true,
    discussedAlertIds: [],
    ...overrides,
  }
}

/** Danışman sekmeleri açılınca yapılan istekler: panel ve bildirim özeti (rozetler). */
export const advisorHomeHandlers: Record<string, () => MockResult> = {
  'GET /api/advisor/dashboard': () => ok(advisorDashboard()),
  'GET /api/notifications/summary': () => ok({ unreadCount: 0, pendingAppointmentCount: 1, pendingDocumentCount: 2 }),
}

/** Öğrenci detayının bölümleri: detay, müfredat, uyarılar, notlar, randevular, belgeler. */
export function studentDetailHandlers(notes: MeetingNote[] = [meetingNote()], canCreate = true): Record<string, () => MockResult> {
  return {
    'GET /api/students/1': () => ok(studentDetail()),
    'GET /api/students/1/curriculum-progress': () => ok(curriculumProgress()),
    'GET /api/students/1/alerts': () => ok(studentAlerts()),
    'GET /api/students/1/meeting-notes': () => ok({ ...page(notes), canCreate }),
    'GET /api/appointments': () => ok(page([])),
    'GET /api/documents': () => ok(documentList([])),
    'GET /api/students/1/info-form': () => ok(emptyForm(1, false)),
    'GET /api/students/1/scholarship-score': () => ok(noFormScore(1)),
  }
}
