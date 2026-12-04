// Sayfa çizilmeden önce temayı uygular (aydınlık/karanlık geçişte yanıp sönme olmasın). Mantık: src/lib/theme.ts
;(function () {
  try {
    var stored = localStorage.getItem('odbs-theme')
    var dark = stored ? stored === 'dark' : window.matchMedia('(prefers-color-scheme: dark)').matches
    document.documentElement.dataset.theme = dark ? 'dark' : 'light'
  } catch {
    document.documentElement.dataset.theme = 'light'
  }
})()
