import { createContext, useContext, useState, useEffect, useCallback, ReactNode } from 'react'
import { notificationApi, NotificationListDto } from '../api/notificationApi'
import { useAuth } from './AuthContext'

interface NotificationContextType {
  notifications: NotificationListDto[]
  unreadCount: number
  loading: boolean
  fetchNotifications: () => Promise<void>
  fetchUnreadCount: () => Promise<void>
  markAsRead: (notificationId: string) => Promise<void>
  markAllAsRead: () => Promise<void>
}

const NotificationContext = createContext<NotificationContextType | undefined>(undefined)

export function NotificationProvider({ children }: { children: ReactNode }) {
  const { user } = useAuth()
  const [notifications, setNotifications] = useState<NotificationListDto[]>([])
  const [unreadCount, setUnreadCount] = useState(0)
  const [loading, setLoading] = useState(false)

  const fetchNotifications = useCallback(async () => {
    setLoading(true)
    try {
      const response = await notificationApi.getNotifications({ pageSize: 10 })
      if (response.success && response.data) {
        setNotifications(response.data.items)
      }
    } catch {
      // Ignore errors
    } finally { setLoading(false) }
  }, [])

  const fetchUnreadCount = useCallback(async () => {
    try {
      const response = await notificationApi.getUnreadCount()
      if (response.success && response.data) {
        setUnreadCount(response.data.count)
      }
    } catch {
      // Ignore errors
    }
  }, [])

  const markAsRead = async (notificationId: string) => {
    try {
      const response = await notificationApi.markAsRead(notificationId)
      if (response.success) {
        setNotifications(prev => prev.map(n => n.id === notificationId ? { ...n, isRead: true } : n))
        setUnreadCount(prev => Math.max(0, prev - 1))
      }
    } catch {
      // Ignore errors
    }
  }

  const markAllAsRead = async () => {
    try {
      const response = await notificationApi.markAllAsRead()
      if (response.success) {
        setNotifications(prev => prev.map(n => ({ ...n, isRead: true })))
        setUnreadCount(0)
      }
    } catch {
      // Ignore errors
    }
  }

  useEffect(() => {
    if (!user) {
      setNotifications([])
      setUnreadCount(0)
      return
    }
    fetchNotifications()
    fetchUnreadCount()

    // Poll for unread count every 30 seconds
    const interval = setInterval(fetchUnreadCount, 30000)
    return () => clearInterval(interval)
  }, [user, fetchNotifications, fetchUnreadCount])

  return (
    <NotificationContext.Provider value={{ notifications, unreadCount, loading, fetchNotifications, fetchUnreadCount, markAsRead, markAllAsRead }}>
      {children}
    </NotificationContext.Provider>
  )
}

export function useNotifications() {
  const context = useContext(NotificationContext)
  if (context === undefined) {
    throw new Error('useNotifications must be used within a NotificationProvider')
  }
  return context
}
