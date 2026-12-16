import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { vi } from 'vitest'
import { resetClientForTests } from '../api/client'
import type { AdvisorDashboard, AuthResponse, InfoFormResponse, StudentDashboard, UserInfo } from '../api/types'
import { App } from '../App'
import { AuthProvider } from '../auth/AuthContext'
import { defaultScoringSettings, noFormScore } from './scoringFixtures'
import { filterCatalog } from './filterCatalogFixture'

type Handler = (request: { body: unknown; headers: Record<string, string>; query: URLSearchParams }) => {
  status: number
  body?: unknown
}

/** Henüz açılmamış bilgi formu yanıtı (8.2: durum "NotStarted", %0). */
export function emptyInfoForm(studentId: number, canEdit: boolean): InfoFormResponse {
  return {
    studentId,
    fields: null,
    birthProvinceName: null,
    familyProvinceName: null,
    submittedAt: null,
    updatedAt: null,
    canEdit,
    scholarships: [],
    photoUploadedAt: null,
    status: 'NotStarted',
    completion: {
      percent: 0,
      filled: 0,
      required: 29,
      missing: [
        { key: 'mobilePhone', label: 'Cep telefonu', step: 1 },
        { key: 'housing', label: 'Kaldığınız yer', step: 2 },
      ],
    },
  }
}

/** Her testte tanımlanmasına gerek olmayan istekler (üst bardaki dönem rozeti). Test kendi yanıtını verebilir. */
export const emailStatus = {
  enabled: true,
  maxRecipients: 500,
  subjectMaxLength: 150,
  bodyMaxLength: 5000,
  placeholders: [
    { key: 'ad', label: 'Öğrencinin adı' },
    { key: 'soyad', label: 'Öğrencinin soyadı' },
    { key: 'ogrenciNo', label: 'Öğrenci numarası' },
    { key: 'danisman', label: 'Danışmanın unvanı ve adı' },
    { key: 'bolum', label: 'Bölüm adı' },
  ],
}

/** Mail penceresindeki gidecek adresler (8.8). */
export const emailRecipients = {
  studentCount: 1,
  messageCount: 1,
  missingPersonalCount: 0,
  items: [
    {
      studentId: 1,
      studentNumber: '220201034',
      firstName: 'Mehmet',
      lastName: 'Yılmaz',
      addresses: [{ address: '220201034@ogr.ornek.edu.tr', source: 'School' }],
    },
  ],
}

/** Öğrencinin danışmana yazdıkları (8.8): açık, danışmanı var, henüz mail yok. */
export const myAdvisorEmails = {
  enabled: true,
  advisorName: 'Dr. Öğr. Üyesi Ayşe Kaya',
  dailyLimit: 5,
  sentLast24Hours: 0,
  subjectMaxLength: 150,
  bodyMaxLength: 5000,
  items: [],
}

const defaultHandlers: Record<string, Handler> = {
  'GET /api/terms/current': () => ({ status: 204 }),
  // Öğrenci listesindeki özel filtrenin alan kataloğu (8.3)
  'GET /api/students/filter-fields': () => ({ status: 200, body: filterCatalog }),
  // Giriş ekranındaki OBİS kaynağı seçicisi (7.2) yalnızca geliştirmede vardır; testlerde yok sayılır
  'GET /api/dev/obis-source': () => ({ status: 404 }),
  // Üst bardaki zil ve menü rozetleri her sayfada sorulur (3.3)
  // Öğrencinin zorunlu randevu bilgilendirmesi (madde 3): testler aksini vermedikçe yok
  'GET /api/appointments/acknowledgements': () => ({ status: 200, body: [] }),
  'GET /api/notifications/summary': () => ({ status: 200, body: { unreadCount: 0, pendingAppointmentCount: 0, pendingDocumentCount: 0 } }),
  // Belge kategorileri ve arşiv (8.6): testler aksini vermedikçe boş
  'GET /api/document-categories': () => ({ status: 200, body: [] }),
  'GET /api/student/document-categories': () => ({ status: 200, body: [] }),
  'GET /api/documents/archive-terms': () => ({ status: 200, body: [] }),
  'GET /api/archive/summary': () => ({
    status: 200,
    body: { terms: [], activeStudentCount: 0, meetingNoteCount: 0, documentCount: 0, closedUnarchivedCategoryCount: 0, formerStudents: [] },
  }),
  // Mail (8.7): açık, hazır şablon yok (testler aksini vermedikçe)
  'GET /api/emails/status': () => ({ status: 200, body: emailStatus }),
  'GET /api/email-templates': () => ({ status: 200, body: [] }),
  // Mail penceresindeki gidecek adresler (8.8): tek öğrenci, okul adresi (testler aksini vermedikçe)
  'POST /api/emails/recipients': () => ({ status: 200, body: emailRecipients }),
  // Öğrenci ana sayfasındaki "Danışmanıma mailler" kartı (8.8): henüz mail yok
  'GET /api/emails/to-advisor': () => ({ status: 200, body: myAdvisorEmails }),
  // Öğrenci detayındaki danışman geçmişi (5.3) ve bilgi formu (5.4) kartları; testlerde kullanılan öğrenci id'leri için boş
  ...Object.fromEntries(
    Array.from({ length: 10 }, (_, i) => i + 1).flatMap((id): [string, Handler][] => [
      [`GET /api/students/${id}/advisor-assignments`, () => ({ status: 200, body: { studentId: id, studentNumber: '', fullName: '', items: [] } })],
      [`GET /api/students/${id}/info-form`, () => ({ status: 200, body: emptyInfoForm(id, false) })],
      // Burs puanı kartı (5.7): formu doldurulmamış öğrenci
      [`GET /api/students/${id}/scholarship-score`, () => ({ status: 200, body: noFormScore(id) })],
      // Gönderilen mailler kartı (8.7)
      [`GET /api/students/${id}/emails`, () => ({ status: 200, body: { items: [], totalCount: 0, page: 1, pageSize: 5 } })],
    ]),
  ),
  // Bölüm başkanının öğrenci listesindeki danışman filtresi (5.8)
  'GET /api/advisors': () => ({ status: 200, body: { items: [], totalCount: 0, page: 1, pageSize: 100 } }),
  // Ayarlar sayfasındaki burs puanlaması bölümü (5.7): kaydedilmemiş, varsayılan ayarlar
  'GET /api/settings/scholarship-scoring': () => ({ status: 200, body: { settings: defaultScoringSettings, updatedAt: null } }),
  // Öğrenci ana sayfasındaki "formu doldur" hatırlatması (5.4)
  'GET /api/student/info-form': () => ({ status: 200, body: emptyInfoForm(1, true) }),
}

/**
 * fetch'i sahteler. Anahtar "METHOD /yol" biçimindedir (sorgu parametreleri hariç; handler'a "query" olarak verilir).
 * Eşleşmeyen istek testi hata ile durdurur. Dönen dizi yapılan çağrıları içerir.
 */
export function mockFetch(handlers: Record<string, Handler>) {
  const calls: { key: string; headers: Record<string, string>; query: URLSearchParams }[] = []
  const allHandlers = { ...defaultHandlers, ...handlers }
  vi.stubGlobal(
    'fetch',
    vi.fn(async (input: string, init: RequestInit = {}) => {
      const url = new URL(input, 'http://localhost')
      const key = `${init.method ?? 'GET'} ${url.pathname}`
      const headers = (init.headers ?? {}) as Record<string, string>
      calls.push({ key, headers, query: url.searchParams })
      const handler = allHandlers[key]
      if (!handler) {
        throw new Error(`Beklenmeyen istek: ${key}`)
      }
      // FormData (dosya yükleme) olduğu gibi verilir; diğer gövdeler JSON'dur
      const body = init.body instanceof FormData ? init.body : init.body ? JSON.parse(String(init.body)) : undefined
      const result = handler({ body, headers, query: url.searchParams })
      return new Response(result.body === undefined ? null : JSON.stringify(result.body), {
        status: result.status,
        headers: { 'Content-Type': 'application/json' },
      })
    }),
  )
  return calls
}

export function user(overrides: Partial<UserInfo> = {}): UserInfo {
  return {
    id: 'u1',
    userName: 'ayse.kaya@selcuk.edu.tr',
    displayName: 'Dr. Öğr. Üyesi Ayşe Kaya',
    roles: ['Advisor'],
    studentId: null,
    advisorId: 1,
    departmentId: null,
    kvkkConsentRequired: false,
    ...overrides,
    // Ayrıca verilmezse kullanıcının geçebileceği roller aktif rolden ibarettir (yalnızca bölüm başkanında ikidir)
    availableRoles: overrides.availableRoles ?? overrides.roles ?? ['Advisor'],
  }
}

export function session(userInfo: UserInfo = user(), accessToken = 'access-1'): AuthResponse {
  return {
    accessToken,
    accessTokenExpiresAt: '2030-01-01T00:00:00Z',
    refreshToken: null,
    refreshTokenExpiresAt: '2030-01-08T00:00:00Z',
    user: userInfo,
  }
}

/** Uygulamayı verilen adreste, gerçek router ve oturum yönetimiyle çizer. */
export function renderApp(path: string) {
  resetClientForTests()
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={queryClient}>
      <MemoryRouter initialEntries={[path]}>
        <AuthProvider>
          <App />
        </AuthProvider>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

/** Boş danışman paneli: danışmanı ana sayfaya ("/panel") yönlendiren testlerde kullanılır. */
export const emptyAdvisorDashboard: AdvisorDashboard = {
  advisorFirstName: 'Ayşe',
  today: '2026-11-20',
  studentCount: 0,
  minClassYear: null,
  maxClassYear: null,
  attentionCount: 0,
  attentionAlertTypes: [],
  followUpCount: 0,
  overdueFollowUpCount: 0,
  attentionStudents: [],
  plannedCount: 0,
  plannedMeetings: [],
  pendingRequestCount: 0,
  oldestPendingCreatedAt: null,
  pendingRequests: [],
  upcomingCount: 0,
  nextSevenDaysCount: 0,
  upcomingAppointments: [],
}

/** Danışman paneli isteğine boş yanıt. */
export const emptyDashboardHandler = {
  'GET /api/advisor/dashboard': () => ({ status: 200, body: emptyAdvisorDashboard }),
}

/** Boş öğrenci ana sayfası: öğrenciyi ana sayfaya ("/ana-sayfa") yönlendiren testlerde kullanılır (3.4). */
export const emptyStudentDashboard: StudentDashboard = {
  today: '2026-11-21',
  firstName: 'Mehmet',
  advisor: null,
  academic: {
    classYear: 3,
    gpa: null,
    lastTermGpa: null,
    totalEcts: 0,
    graduationEcts: 240,
    currentTermLabel: null,
    currentTermEcts: 0,
    obisLastSyncedAt: null,
  },
  nextAppointment: null,
  upcomingCount: 0,
  proposals: [],
  proposedCount: 0,
  pendingRequestCount: 0,
  documentCorrectionCount: 0,
  documentPendingCount: 0,
  sharedNotes: [],
  sharedNoteCount: 0,
}

/** Öğrenci ana sayfası isteğine boş yanıt. */
export const emptyStudentDashboardHandler = {
  'GET /api/student/dashboard': () => ({ status: 200, body: emptyStudentDashboard }),
}

/** Öğrenci detayındaki randevular kartı için boş yanıt (3.4). */
export const emptyAppointmentsHandler = {
  'GET /api/appointments': () => ({ status: 200, body: { items: [], totalCount: 0, page: 1, pageSize: 5 } }),
}

/** Öğrenci detayındaki belgeler kartı için boş yanıt (3.2). */
export const emptyDocumentsHandler = {
  'GET /api/documents': () => ({
    status: 200,
    body: { items: [], totalCount: 0, page: 1, pageSize: 10, canUpload: false, pendingCount: 0, maxPending: 10 },
  }),
}

type UploadHandler = (request: { url: string; body: FormData; headers: Record<string, string> }) =>
  | { status: number; body?: unknown }
  | Promise<{ status: number; body?: unknown }>

/**
 * Dosya yüklemesi XMLHttpRequest ile yapılır (ilerleme için); fetch sahtesi onu yakalamaz. Bu yardımcı XHR'ı sahteler:
 * gönderimde ilerleme olayları (%50, %100) üretir, sonra handler'ın yanıtını verir. Handler bitmeyen bir Promise dönerse
 * istek askıda kalır (iptal testi). Dönen dizi yapılan yüklemeleri içerir.
 */
export function mockXhrUpload(handler: UploadHandler) {
  const uploads: { url: string; body: FormData; headers: Record<string, string>; aborted: boolean }[] = []

  class FakeXhr {
    status = 0
    responseText = ''
    withCredentials = false
    upload: { onprogress: ((event: { lengthComputable: boolean; loaded: number; total: number }) => void) | null } = { onprogress: null }
    onload: (() => void) | null = null
    onerror: (() => void) | null = null
    onabort: (() => void) | null = null
    private url = ''
    private headers: Record<string, string> = {}
    private record: (typeof uploads)[number] | null = null

    open(_method: string, url: string) {
      this.url = url
    }

    setRequestHeader(name: string, value: string) {
      this.headers[name] = value
    }

    abort() {
      if (this.record) this.record.aborted = true
      this.onabort?.()
    }

    send(body: FormData) {
      this.record = { url: this.url, body, headers: this.headers, aborted: false }
      uploads.push(this.record)
      const record = this.record
      void (async () => {
        this.upload.onprogress?.({ lengthComputable: true, loaded: 50, total: 100 })
        const result = await handler({ url: this.url, body, headers: this.headers })
        if (record.aborted) return
        this.upload.onprogress?.({ lengthComputable: true, loaded: 100, total: 100 })
        this.status = result.status
        this.responseText = result.body === undefined ? '' : JSON.stringify(result.body)
        this.onload?.()
      })()
    }
  }

  vi.stubGlobal('XMLHttpRequest', FakeXhr)
  return uploads
}
