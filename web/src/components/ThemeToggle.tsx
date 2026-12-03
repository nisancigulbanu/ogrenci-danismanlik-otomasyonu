import { Moon, Sun } from 'lucide-react'
import { useTheme } from '../lib/theme'
import styles from './ThemeToggle.module.css'

/**
 * Aydınlık / karanlık mod düğmesi (üst bar, giriş ve hesap kurulumu ekranları).
 * onDark: koyu (lacivert) bir zeminin üstünde duruyorsa.
 */
export function ThemeToggle({ onDark = false }: { onDark?: boolean }) {
  const [theme, setTheme] = useTheme()
  const dark = theme === 'dark'
  return (
    <button
      type="button"
      className={`${styles.toggle} ${onDark ? styles.onDark : ''}`}
      aria-label="Karanlık mod"
      aria-pressed={dark}
      title={dark ? 'Aydınlık moda geç' : 'Karanlık moda geç'}
      onClick={() => setTheme(dark ? 'light' : 'dark')}
    >
      {dark ? <Sun size={20} aria-hidden="true" /> : <Moon size={20} aria-hidden="true" />}
    </button>
  )
}
