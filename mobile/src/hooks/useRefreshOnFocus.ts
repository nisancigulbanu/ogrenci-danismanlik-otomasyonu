import { useFocusEffect } from 'expo-router'
import { useCallback, useRef } from 'react'

/**
 * Ekran yeniden odağa gelince (sekmeye dönüş, bildirimden gelme, geri tuşu) veriyi yeniler. Sekme ekranları bellekte
 * kaldığı için react-query kendiliğinden yeniden sorgulamaz; örneğin danışman bu arada saat önerdiyse liste eski
 * kalırdı. İlk açılışta çağrılmaz (sorgu zaten o an yapılır).
 */
export function useRefreshOnFocus(refetch: () => unknown) {
  const firstFocus = useRef(true)
  useFocusEffect(
    useCallback(() => {
      if (firstFocus.current) {
        firstFocus.current = false
        return
      }
      void refetch()
    }, [refetch]),
  )
}
