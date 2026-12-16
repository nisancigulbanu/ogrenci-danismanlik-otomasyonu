import { Navigate, Route, Routes } from 'react-router'
import { ArchivePage } from './pages/archive/ArchivePage'
import { ArchivedStudentPage } from './pages/archive/ArchivedStudentPage'
import { homePathFor } from './auth/paths'
import { useAuth } from './auth/useAuth'
import { RequireAuth } from './auth/RequireAuth'
import { RequireRole } from './auth/RequireRole'
import { AppShell } from './layout/AppShell'
import { navigationByRole } from './layout/navigation'
import { KvkkConsentPage } from './pages/KvkkConsentPage'
import { KvkkPrivacyPage } from './pages/KvkkPrivacyPage'
import { AdvisorAppointmentsPage } from './pages/appointments/AdvisorAppointmentsPage'
import { StudentAppointmentsPage } from './pages/appointments/StudentAppointmentsPage'
import { AdvisorAssignmentPage } from './pages/assignments/AdvisorAssignmentPage'
import { DepartmentAvailabilityPage } from './pages/availability/DepartmentAvailabilityPage'
import { AdvisorDocumentsPage } from './pages/documents/AdvisorDocumentsPage'
import { EmailsPage } from './pages/emails/EmailsPage'
import { StudentDocumentsPage } from './pages/documents/StudentDocumentsPage'
import { StudentHomePage } from './pages/home/StudentHomePage'
import { LoginPage } from './pages/LoginPage'
import { NotificationsPage } from './pages/notifications/NotificationsPage'
import { PlaceholderPage } from './pages/PlaceholderPage'
import { StudentInfoFormPage } from './pages/infoForm/StudentInfoFormPage'
import { AdvisorPanelPage } from './pages/panel/AdvisorPanelPage'
import { ObisConnectionPage } from './pages/settings/ObisConnectionPage'
import { SettingsPage } from './pages/settings/SettingsPage'
import { StudentDetailPage } from './pages/students/StudentDetailPage'
import { StudentListPage } from './pages/students/StudentListPage'
import { SyncPage } from './pages/sync/SyncPage'

/** Gerçek ekranı olan sayfalar; diğer menü sayfaları yol haritasına göre eklenene kadar yer tutucudur. */
const implementedPaths = new Set(['/panel', '/ana-sayfa','/ogrencilerim', '/randevular', '/randevularim', '/belgeler', '/belgelerim', '/ogrenciler', '/danisman-atama', '/gorusme-saatleri', '/ayarlar', '/senkronizasyon', '/obis-baglantisi'])
const placeholderPaths = [...new Set(Object.values(navigationByRole).flatMap((items) => items.map((i) => i.path)))].filter(
  (path) => !implementedPaths.has(path),
)

/** Giriş yapmış kullanıcıyı rolünün ana sayfasına yönlendirir. */
function HomeRedirect() {
  const { user } = useAuth()
  return user ? <Navigate to={homePathFor(user)} replace /> : null
}

export function App() {
  return (
    <Routes>
      <Route path="/giris" element={<LoginPage />} />
      {/* KVKK metinleri herkese açık; giriş yapmış kullanıcı rıza durumunu da görür (9.3) */}
      <Route path="/kvkk-ve-gizlilik" element={<KvkkPrivacyPage />} />

      {/* Hesap kurulumu: KVKK onayı (RequireAuth ve sunucudaki hesap kapısı zorlar) */}
      <Route
        path="/kvkk"
        element={
          <RequireAuth step="kvkk">
            <KvkkConsentPage />
          </RequireAuth>
        }
      />

      <Route
        element={
          <RequireAuth step="app">
            <AppShell />
          </RequireAuth>
        }
      >
        <Route index element={<HomeRedirect />} />
        {/* Bildirimler tüm roller için (3.3) */}
        <Route path="/bildirimler" element={<NotificationsPage />} />
        <Route
          path="/panel"
          element={
            <RequireRole roles={['Advisor']}>
              <AdvisorPanelPage />
            </RequireRole>
          }
        />
        <Route
          path="/ana-sayfa"
          element={
            <RequireRole roles={['Student']}>
              <StudentHomePage />
            </RequireRole>
          }
        />
        <Route
          path="/ogrencilerim"
          element={
            <RequireRole roles={['Advisor']}>
              <StudentListPage mode="advisor" />
            </RequireRole>
          }
        />
        <Route
          path="/ogrencilerim/:id"
          element={
            <RequireRole roles={['Advisor']}>
              <StudentDetailPage />
            </RequireRole>
          }
        />
        <Route
          path="/randevular"
          element={
            <RequireRole roles={['Advisor']}>
              <AdvisorAppointmentsPage />
            </RequireRole>
          }
        />
        <Route
          path="/randevularim"
          element={
            <RequireRole roles={['Student']}>
              <StudentAppointmentsPage />
            </RequireRole>
          }
        />
        <Route
          path="/bilgi-formum"
          element={
            <RequireRole roles={['Student']}>
              <StudentInfoFormPage />
            </RequireRole>
          }
        />
        <Route
          path="/belgeler"
          element={
            <RequireRole roles={['Advisor']}>
              <AdvisorDocumentsPage />
            </RequireRole>
          }
        />
        <Route
          path="/mailler"
          element={
            <RequireRole roles={['Advisor']}>
              <EmailsPage />
            </RequireRole>
          }
        />
        <Route
          path="/belgelerim"
          element={
            <RequireRole roles={['Student']}>
              <StudentDocumentsPage />
            </RequireRole>
          }
        />
        <Route
          path="/ogrenciler"
          element={
            <RequireRole roles={['DepartmentAdmin']}>
              <StudentListPage mode="department" />
            </RequireRole>
          }
        />
        <Route
          path="/ogrenciler/:id"
          element={
            <RequireRole roles={['DepartmentAdmin']}>
              <StudentDetailPage mode="department" />
            </RequireRole>
          }
        />
        <Route
          path="/arsiv"
          element={
            <RequireRole roles={['Advisor']}>
              <ArchivePage mode="advisor" />
            </RequireRole>
          }
        />
        <Route
          path="/arsiv/:id"
          element={
            <RequireRole roles={['Advisor']}>
              <ArchivedStudentPage mode="advisor" />
            </RequireRole>
          }
        />
        <Route
          path="/bolum-arsivi"
          element={
            <RequireRole roles={['DepartmentAdmin']}>
              <ArchivePage mode="department" />
            </RequireRole>
          }
        />
        <Route
          path="/bolum-arsivi/:id"
          element={
            <RequireRole roles={['DepartmentAdmin']}>
              <ArchivedStudentPage mode="department" />
            </RequireRole>
          }
        />
        <Route
          path="/danisman-atama"
          element={
            <RequireRole roles={['DepartmentAdmin']}>
              <AdvisorAssignmentPage />
            </RequireRole>
          }
        />
        <Route
          path="/gorusme-saatleri"
          element={
            <RequireRole roles={['DepartmentAdmin']}>
              <DepartmentAvailabilityPage />
            </RequireRole>
          }
        />
        <Route
          path="/ayarlar"
          element={
            <RequireRole roles={['DepartmentAdmin']}>
              <SettingsPage />
            </RequireRole>
          }
        />
        <Route
          path="/obis-baglantisi"
          element={
            <RequireRole roles={['DepartmentAdmin', 'SystemAdmin']}>
              <ObisConnectionPage />
            </RequireRole>
          }
        />
        <Route
          path="/senkronizasyon"
          element={
            <RequireRole roles={['SystemAdmin']}>
              <SyncPage />
            </RequireRole>
          }
        />
        {placeholderPaths.map((path) => (
          <Route key={path} path={path} element={<PlaceholderPage />} />
        ))}
        <Route path="*" element={<PlaceholderPage />} />
      </Route>
    </Routes>
  )
}
