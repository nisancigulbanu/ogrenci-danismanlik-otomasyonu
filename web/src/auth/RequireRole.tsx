import type { ReactNode } from 'react'
import type { Role } from '../api/types'
import { PageHeader } from '../components/PageHeader'
import { useAuth } from './useAuth'

/** Sayfayı yalnızca belirtilen rollere gösterir. (Yalnızca arayüz; asıl yetki kontrolü sunucudadır.) */
export function RequireRole({ roles, children }: { roles: Role[]; children: ReactNode }) {
  const { hasRole } = useAuth()
  if (!roles.some(hasRole)) {
    return <PageHeader title="Erişim yok" description="Bu sayfayı görüntüleme yetkiniz bulunmuyor." />
  }
  return children
}
