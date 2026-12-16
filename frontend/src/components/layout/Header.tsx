import { ThemeToggle } from '../common/ThemeToggle'
import { useAuth } from '../../hooks/useAuth'
import { useNotifications } from '../../hooks/useNotifications'
import { Bell, User, Menu, ChevronDown, LogOut } from 'lucide-react'
import { clsx } from 'clsx'
import { useState, useRef, useEffect } from 'react'
import { NavLink } from 'react-router-dom'

interface HeaderProps {
  onMenuClick?: () => void
  sidebarCollapsed?: boolean
}

export function Header({ onMenuClick, sidebarCollapsed = false }: HeaderProps) {
  const { user, logout } = useAuth()
  const { notifications, unreadCount, loading, error, markAsRead, markAllAsRead, fetchNotifications } = useNotifications()
  const [showNotifications, setShowNotifications] = useState(false)
  const [showUserMenu, setShowUserMenu] = useState(false)
  const notificationRef = useRef<HTMLDivElement>(null)
  const userMenuRef = useRef<HTMLDivElement>(null)

  useEffect(() => {
    const handleClickOutside = (event: MouseEvent) => {
      if (notificationRef.current && !notificationRef.current.contains(event.target as Node)) {
        setShowNotifications(false)
      }
      if (userMenuRef.current && !userMenuRef.current.contains(event.target as Node)) {
        setShowUserMenu(false)
      }
    }

    document.addEventListener('mousedown', handleClickOutside)
    return () => document.removeEventListener('mousedown', handleClickOutside)
  }, [])

  const handleNotificationClick = async (notification: { id: string; isRead: boolean }) => {
    if (!notification.isRead) await markAsRead(notification.id)
    setShowNotifications(false)
  }

  const handleMarkAllRead = async () => {
    await markAllAsRead()
    setShowNotifications(false)
  }

  return (
    <header
      className={clsx(
        'fixed top-0 right-0 z-30 h-16 bg-panel border-b border-line flex items-center justify-between px-4 transition-all duration-300',
        sidebarCollapsed ? 'left-0 lg:left-16' : 'left-0 lg:left-64'
      )}
      role="banner"
    >
      <div className="flex items-center gap-4">
        <button
          onClick={onMenuClick}
          className="lg:hidden p-2 rounded-lg text-muted hover:text-secondary hover:bg-hover transition-colors"
          aria-label="Open menu"
        >
          <Menu className="h-6 w-6" />
        </button>
        <h1 className="text-xl font-semibold text-ink hidden sm:block">
          WealthFlow
        </h1>
      </div>

      <div className="flex items-center gap-4">
        <ThemeToggle />
        <div className="relative" ref={notificationRef}>
          <button
            onClick={() => { if (!showNotifications) void fetchNotifications(); setShowNotifications(!showNotifications) }}
            className="relative p-2 rounded-lg text-muted hover:text-secondary hover:bg-hover transition-colors"
            aria-label={`Notifications${unreadCount > 0 ? ` (${unreadCount} unread)` : ''}`}
            aria-expanded={showNotifications}
            aria-haspopup="true"
          >
            <Bell className="h-5 w-5" />
            {unreadCount > 0 && (
              <span className="absolute -top-1 -right-1 h-5 w-5 rounded-full bg-danger-button text-white text-xs font-medium flex items-center justify-center">
                {unreadCount > 9 ? '9+' : unreadCount}
              </span>
            )}
          </button>

          {showNotifications && (
            <div className="absolute -right-14 sm:right-0 mt-2 w-80 max-w-[calc(100vw-2rem)] bg-raised rounded-lg shadow-raised border border-line z-50 animate-slide-in">
              <div className="flex items-center justify-between p-3 border-b border-line">
                <h3 className="font-semibold text-ink">Notifications</h3>
                {unreadCount > 0 && (
                  <button
                    onClick={handleMarkAllRead}
                    className="text-xs text-accent hover:text-accent font-medium"
                  >
                    Mark all read
                  </button>
                )}
              </div>
              <div className="max-h-96 overflow-y-auto">
                {error && <p role="alert" className="p-3 text-sm">{error}</p>}
                {notifications.length === 0 && !error ? (
                  <div className="p-6 text-center text-muted text-sm">
                    {loading ? 'Loading notifications…' : 'No notifications'}
                  </div>
                ) : (
                  notifications.slice(0, 10).map((notification) => (
                    <button
                      key={notification.id}
                      onClick={() => handleNotificationClick(notification)}
                      className={clsx(
                        'w-full p-3 text-left hover:bg-hover transition-colors border-b border-line last:border-0',
                        !notification.isRead && 'bg-active/50'
                      )}
                    >
                      <p className={clsx('font-medium text-sm', !notification.isRead && 'text-ink')}>
                        {notification.title}
                      </p>
                      <p className="text-xs text-muted mt-0.5 truncate">
                        {new Date(notification.createdAt).toLocaleString()}
                      </p>
                    </button>
                  ))
                )}
              </div>
            </div>
          )}
        </div>

        <div className="relative" ref={userMenuRef}>
          <button
            onClick={() => setShowUserMenu(!showUserMenu)}
            className="flex items-center gap-2 p-1.5 rounded-lg hover:bg-hover transition-colors"
            aria-label="User menu"
            aria-expanded={showUserMenu}
            aria-haspopup="true"
          >
            <div className="h-8 w-8 rounded-full bg-active flex items-center justify-center">
              <User className="h-5 w-5 text-accent" />
            </div>
            <span className="hidden md:block max-w-48 truncate text-sm font-medium text-secondary">
              {user?.email?.split('@')[0] || 'User'}
            </span>
            <ChevronDown className="h-4 w-4 text-muted hidden md:block" />
          </button>

          {showUserMenu && (
            <div className="absolute right-0 mt-2 w-48 break-words bg-raised rounded-lg shadow-raised border border-line z-50 animate-slide-in py-1">
              <div className="px-4 py-2 border-b border-line">
                <p className="text-sm font-medium text-ink">{user?.email}</p>
                <p className="text-xs text-muted capitalize">{user?.roles[0]?.toLowerCase() || 'user'}</p>
              </div>
              <NavLink
                to="/profile"
                onClick={() => setShowUserMenu(false)}
                className="flex items-center gap-2 px-4 py-2 text-sm text-secondary hover:bg-hover transition-colors"
              >
                <User className="h-4 w-4" />
                Profile
              </NavLink>
              <button
                onClick={() => { logout(); setShowUserMenu(false); }}
                className="flex items-center gap-2 w-full px-4 py-2 text-sm text-danger hover:bg-danger-soft transition-colors"
              >
                <LogOut className="h-4 w-4" />
                Logout
              </button>
            </div>
          )}
        </div>
      </div>
    </header>
  )
}
