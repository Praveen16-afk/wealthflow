import { createContext, useContext, useEffect, useLayoutEffect, useMemo, useState, type ReactNode } from 'react'

type Theme = 'light' | 'dark'
const storageKey = 'wealthflow.theme'
const system = window.matchMedia('(prefers-color-scheme: dark)')
const systemTheme = (): Theme => system.matches ? 'dark' : 'light'
const preference = (value: string | null) => value === 'dark' || value === 'light' ? value : null

const ThemeContext = createContext<{ theme: Theme; toggleTheme: () => void } | null>(null)

export function ThemeProvider({ children }: { children: ReactNode }) {
  const [choice, setChoice] = useState<Theme | null>(() => {
    try { return preference(localStorage.getItem(storageKey)) }
    catch { return null }
  })
  const [device, setDevice] = useState(systemTheme)
  const theme = choice ?? device

  useLayoutEffect(() => {
    document.documentElement.dataset.theme = theme
  }, [theme])

  useEffect(() => {
    const updateDevice = () => setDevice(systemTheme())
    function sync(event: StorageEvent) {
      if (event.key === storageKey || event.key === null) setChoice(preference(event.newValue))
    }
    system.addEventListener('change', updateDevice)
    window.addEventListener('storage', sync)
    updateDevice()
    return () => {
      system.removeEventListener('change', updateDevice)
      window.removeEventListener('storage', sync)
    }
  }, [])

  const value = useMemo(() => ({
    theme,
    toggleTheme() {
      const next = theme === 'dark' ? 'light' : 'dark'
      setChoice(next)
      try { localStorage.setItem(storageKey, next) }
      catch { /* Keep the selection for this tab when storage is unavailable. */ }
    },
  }), [theme])

  return <ThemeContext.Provider value={value}>{children}</ThemeContext.Provider>
}

export function useTheme() {
  const value = useContext(ThemeContext)
  if (!value) throw new Error('useTheme requires ThemeProvider')
  return value
}
