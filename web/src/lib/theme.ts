import { useSyncExternalStore } from 'react'

/**
 * Aydınlık / karanlık tema (7.4). Seçim tarayıcıda saklanır ("odbs-theme"); hiç seçim yapılmamışsa sistem ayarına uyulur.
 * Tema <html data-theme="…"> özniteliğiyle uygulanır, renkler styles/tokens.css'te. İlk çizimden önceki ayar public/theme-init.js'te.
 */
export type Theme = 'light' | 'dark'

const STORAGE_KEY = 'odbs-theme'
const listeners = new Set<() => void>()

function systemTheme(): Theme {
  return typeof window !== 'undefined' && window.matchMedia?.('(prefers-color-scheme: dark)').matches ? 'dark' : 'light'
}

function storedTheme(): Theme | null {
  try {
    const value = localStorage.getItem(STORAGE_KEY)
    return value === 'dark' || value === 'light' ? value : null
  } catch {
    return null
  }
}

export function getTheme(): Theme {
  const applied = document.documentElement.dataset.theme
  return applied === 'dark' || applied === 'light' ? applied : (storedTheme() ?? systemTheme())
}

export function setTheme(theme: Theme): void {
  document.documentElement.dataset.theme = theme
  try {
    localStorage.setItem(STORAGE_KEY, theme)
  } catch {
    // Saklanamazsa (gizli sekme vb.) yalnızca bu oturumda geçerli olur
  }
  listeners.forEach((listener) => listener())
}

function subscribe(listener: () => void) {
  listeners.add(listener)
  return () => listeners.delete(listener)
}

export function useTheme(): [Theme, (theme: Theme) => void] {
  const theme = useSyncExternalStore(subscribe, getTheme, () => 'light' as Theme)
  return [theme, setTheme]
}
