import { useQuery } from '@tanstack/react-query'
import { useEffect, useMemo } from 'react'
import { apiDownload } from '../../api/client'

/**
 * Fotoğrafı yetkili istekle indirip sayfada gösterilecek geçici adres (blob:) üretir. Access token yalnızca bellekte
 * olduğu için <img src="/api/..."> kullanılamaz; ayrıca fotoğrafın herkese açık bir adresi yoktur.
 * uploadedAt anahtarın parçasıdır: fotoğraf değişince yenisi indirilir. Adres değişince ya da bileşen kapanınca
 * eskisi serbest bırakılır.
 */
export function usePhotoUrl(path: string, uploadedAt: string | null | undefined): string | null {
  const query = useQuery({
    queryKey: ['photo', path, uploadedAt],
    queryFn: () => apiDownload(path),
    enabled: Boolean(uploadedAt),
    staleTime: Infinity,
  })
  const url = useMemo(() => (query.data && uploadedAt ? URL.createObjectURL(query.data) : null), [query.data, uploadedAt])
  useEffect(
    () => () => {
      if (url) URL.revokeObjectURL(url)
    },
    [url],
  )
  return url
}
