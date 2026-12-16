import { Moon, Sun } from 'lucide-react'
import { useId, useState } from 'react'
import { useTheme } from '../../contexts/ThemeContext'

export function ThemeToggle() {
  const { theme, toggleTheme } = useTheme()
  const tooltipId = useId()
  const [dismissed, setDismissed] = useState(false)
  const label = theme === 'dark' ? 'Switch to light mode' : 'Switch to dark mode'

  return <button type="button" className="theme-toggle" aria-label={label} aria-labelledby={tooltipId}
    onClick={() => { setDismissed(true); toggleTheme() }}
    onPointerEnter={() => setDismissed(false)} onFocus={() => setDismissed(false)}
    onKeyDown={event => { if (event.key === 'Escape') setDismissed(true) }}>
    <Sun aria-hidden="true" size={20} />
    <Moon aria-hidden="true" size={20} />
    <span id={tooltipId} role="tooltip" hidden={dismissed}>{label}</span>
  </button>
}
