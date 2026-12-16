import axiosInstance from './axiosInstance'

export interface NotificationDto {
  id: string
  title: string
  message: string | null
  type: string
  referenceId: string | null
  referenceType: string | null
  isRead: boolean
  createdAt: string
  readAt: string | null
}

export interface NotificationListDto {
  id: string
  title: string
  message: string | null
  referenceId: string | null
  type: string
  isRead: boolean
  createdAt: string
}

export interface UnreadCountDto {
  count: number
}

export interface PagedResult<T> {
  items: T[]
  pageNumber: number
  pageSize: number
  totalCount: number
  totalPages: number
  hasPreviousPage: boolean
  hasNextPage: boolean
}

export interface ApiResponse<T> {
  success: boolean
  message: string
  data: T | null
  errors: string[]
}

export const notificationApi = {
  getNotifications: async (params?: {
    pageNumber?: number
    pageSize?: number
    unreadOnly?: boolean
  }): Promise<ApiResponse<PagedResult<NotificationListDto>>> => {
    const response = await axiosInstance.get('/notifications', { params })
    return response.data
  },

  getUnreadCount: async (): Promise<ApiResponse<UnreadCountDto>> => {
    const response = await axiosInstance.get('/notifications/unread-count')
    return response.data
  },

  markAsRead: async (notificationId: string): Promise<ApiResponse<string>> => {
    const response = await axiosInstance.put(`/notifications/${notificationId}/read`)
    return response.data
  },

  markAllAsRead: async (): Promise<ApiResponse<string>> => {
    const response = await axiosInstance.put('/notifications/read-all')
    return response.data
  },
}
