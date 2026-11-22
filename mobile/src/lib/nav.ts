import { router, type Href } from 'expo-router'

/**
 * Ekrana gider; hedef başka bir sekmenin Stack'indeyse altına o Stack'in kök ekranı (liste) da eklenir. Böylece geri
 * tuşu listeye döner ve sekmeye sonra dönüldüğünde eski form/detay açık kalmaz. (expo-router, Stack'in
 * initialRouteName ayarını yalnızca withAnchor ile uygular; aynı Stack içindeki geçişte seçenek etkisizdir.)
 */
export function go(href: Href) {
  router.push(href, { withAnchor: true })
}
