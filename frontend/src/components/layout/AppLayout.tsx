import { useState } from 'react'
import { Outlet } from 'react-router-dom'
import { Sidebar } from './Sidebar'
import { Header } from './Header'
import { clsx } from 'clsx'

export function AppLayout() {
  const [sidebarCollapsed, setSidebarCollapsed] = useState(false)

  const [mobileMenuOpen, setMobileMenuOpen] = useState(false)
  return (
    <div className="min-h-screen bg-warm-50">
      <div className={clsx('lg:block', !mobileMenuOpen && 'hidden')}>
        <Sidebar collapsed={sidebarCollapsed} onToggle={() => {
          if (window.matchMedia('(min-width: 1024px)').matches) setSidebarCollapsed(!sidebarCollapsed)
          else setMobileMenuOpen(false)
        }} onNavigate={() => setMobileMenuOpen(false)} />
      </div>
      <Header onMenuClick={() => setMobileMenuOpen(!mobileMenuOpen)} sidebarCollapsed={sidebarCollapsed} />
      <main
        className={clsx(
          'pt-16 min-h-screen transition-all duration-300',
          sidebarCollapsed ? 'lg:pl-16' : 'lg:pl-64'
        )}
      >
        <div className="p-4 lg:p-6">
          <Outlet />
        </div>
      </main>
    </div>
  )
}
