import { Navigate, Route, Routes } from 'react-router'
import { homePathFor } from './auth/paths'
import { useAuth } from './auth/useAuth'
import { RequireAuth } from './auth/RequireAuth'
import { AppShell } from './layout/AppShell'
import { navigationByRole } from './layout/navigation'
import { ChangePasswordPage } from './pages/ChangePasswordPage'
import { KvkkConsentPage } from './pages/KvkkConsentPage'
import { LoginPage } from './pages/LoginPage'
import { PlaceholderPage } from './pages/PlaceholderPage'

/** Tüm menü sayfalarının yolları (henüz yer tutucu; ekranlar yol haritasına göre eklenecek). */
const menuPaths = [...new Set(Object.values(navigationByRole).flatMap((items) => items.map((i) => i.path)))]

/** Giriş yapmış kullanıcıyı rolünün ana sayfasına yönlendirir. */
function HomeRedirect() {
  const { user } = useAuth()
  return user ? <Navigate to={homePathFor(user)} replace /> : null
}

export function App() {
  return (
    <Routes>
      <Route path="/giris" element={<LoginPage />} />

      {/* Hesap kurulumu: önce şifre, sonra KVKK (sıra RequireAuth ve sunucu tarafından zorlanır) */}
      <Route
        path="/sifre-degistir"
        element={
          <RequireAuth step="password">
            <ChangePasswordPage />
          </RequireAuth>
        }
      />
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
        {menuPaths.map((path) => (
          <Route key={path} path={path} element={<PlaceholderPage />} />
        ))}
        <Route path="*" element={<PlaceholderPage />} />
      </Route>
    </Routes>
  )
}
