import { useMutation, useQueryClient } from '@tanstack/react-query'

/** Belge listesini değiştiren istek; başarılı olunca tüm belge listeleri (öğrenci, danışman, öğrenci detayı) yenilenir. */
export function useDocumentMutation<TVariables, TResult>(mutationFn: (variables: TVariables) => Promise<TResult>, onSuccess?: () => void) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn,
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['documents'] }),
        // Danışmanın kategorilerindeki "kim yükledi" ve öğrencinin istenen belgeler kartı
        queryClient.invalidateQueries({ queryKey: ['document-categories'] }),
        // Öğrenci ana sayfasındaki belge durumu sayıları
        queryClient.invalidateQueries({ queryKey: ['student-dashboard'] }),
        // Menü rozeti (incelenecek belgeler) ve bildirimler
        queryClient.invalidateQueries({ queryKey: ['notifications'] }),
      ])
      onSuccess?.()
    },
  })
}
