import { NavLink, useLocation } from 'react-router-dom'
import { useAuth } from '../../hooks/useAuth'
import {
  LayoutDashboard,
  User,
  CreditCard,
  FileText,
  Ticket,
  Users,
  Settings,
  LogOut,
  ChevronLeft,
  ChevronRight,
  Building2,
  HelpCircle,
} from 'lucide-react'
import { clsx } from 'clsx'

interface SidebarProps {
  onNavigate?: () => void
  collapsed?: boolean
  onToggle?: () => void
}

const navigation = {
  customer: [
    { path: '/dashboard', label: 'Dashboard', icon: LayoutDashboard },
    { path: '/profile', label: 'Profile', icon: User },
    { path: '/products', label: 'Products', icon: CreditCard },
    { path: '/applications', label: 'My Applications', icon: FileText },
    { path: '/tickets', label: 'Support Tickets', icon: Ticket },
  ],
  admin: [
    { path: '/admin', label: 'Dashboard', icon: LayoutDashboard },
    { path: '/admin/applications', label: 'Applications', icon: FileText },
    { path: '/admin/customers', label: 'Customers', icon: Users },
  ],
  support: [
    { path: '/support', label: 'Ticket Queue', icon: Ticket },
  ],
}

export function Sidebar({ collapsed = false, onToggle, onNavigate }: SidebarProps) {
  const { user, hasRole, logout } = useAuth()
  const location = useLocation()

  const isAdmin = hasRole('Admin')
  const isSupport = hasRole('SupportAgent')
  const isCustomer = hasRole('Customer')

  const getNavItems = () => {
    const items = [...(isCustomer ? navigation.customer : [])]
    if (isAdmin) items.push(...navigation.admin)
    if (isSupport || isAdmin) items.push(...navigation.support)
    return items
  }

  const navItems = getNavItems()

  return (
    <aside
      className={clsx(
        'fixed left-0 top-0 z-40 h-screen bg-white border-r border-gray-200 transition-all duration-300 flex flex-col',
        collapsed ? 'w-16' : 'w-64'
      )}
      aria-label="Main navigation"
    >
      <div className="flex h-16 items-center justify-between px-4 border-b border-gray-100">
        {!collapsed && (
          <NavLink to="/dashboard" className="flex items-center gap-2">
            <div className="h-8 w-8 rounded-lg bg-teal-600 flex items-center justify-center">
              <Building2 className="h-5 w-5 text-white" />
            </div>
            <span className="font-semibold text-lg text-navy-900">WealthFlow</span>
          </NavLink>
        )}
        {collapsed && (
          <NavLink to="/dashboard" className="flex items-center justify-center" aria-label="WealthFlow Home">
            <div className="h-8 w-8 rounded-lg bg-teal-600 flex items-center justify-center">
              <Building2 className="h-5 w-5 text-white" />
            </div>
          </NavLink>
        )}
        <button
          onClick={onToggle}
          className={clsx(
            'p-2 rounded-lg text-gray-500 hover:text-gray-700 hover:bg-gray-100 transition-colors',
            collapsed && 'ml-auto'
          )}
          aria-label={collapsed ? 'Expand sidebar' : 'Collapse sidebar'}
          aria-expanded={!collapsed}
        >
          {collapsed ? <ChevronRight className="h-5 w-5" /> : <ChevronLeft className="h-5 w-5" />}
        </button>
      </div>

      <nav className="flex-1 overflow-y-auto p-4 space-y-1" aria-label="Navigation">
        {navItems.map((item) => {
          const isActive = location.pathname === item.path || 
            (item.path !== '/dashboard' && location.pathname.startsWith(item.path + '/'))
          
          return (
            <NavLink
              key={item.path}
              to={item.path} onClick={onNavigate}
              className={({ isActive: active }) => clsx(
                'flex items-center gap-3 px-3 py-2.5 rounded-lg text-sm font-medium transition-colors',
                active
                  ? 'bg-teal-50 text-teal-700'
                  : 'text-gray-600 hover:bg-gray-50 hover:text-gray-900',
                collapsed && 'justify-center'
              )}
              aria-current={isActive ? 'page' : undefined}
              title={collapsed ? item.label : undefined}
            >
              <item.icon className={clsx('h-5 w-5 flex-shrink-0', isActive && 'text-teal-600')} aria-hidden="true" />
              {!collapsed && <span>{item.label}</span>}
            </NavLink>
          )
        })}
      </nav>

      <div className="p-4 border-t border-gray-100">
        {!collapsed && (
          <div className="mb-3 px-3 py-2">
            <p className="text-xs font-medium text-gray-500 uppercase tracking-wider">
              {user?.email}
            </p>
            <p className="text-xs text-gray-400 capitalize">
              {user?.roles[0]?.toLowerCase() || 'user'}
            </p>
          </div>
        )}
        <NavLink
          to="/"
          onClick={() => logout()}
          className={clsx(
            'flex items-center gap-3 px-3 py-2.5 rounded-lg text-sm font-medium text-red-600 hover:bg-red-50 transition-colors',
            collapsed && 'justify-center'
          )}
          title={collapsed ? 'Logout' : undefined}
        >
          <LogOut className="h-5 w-5 flex-shrink-0" aria-hidden="true" />
          {!collapsed && <span>Logout</span>}
        </NavLink>
      </div>
    </aside>
  )
}
