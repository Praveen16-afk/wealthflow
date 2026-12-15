import axiosInstance from './axiosInstance'

export const ticketStatuses = ['Open', 'InProgress', 'Closed'] as const
export type TicketStatus = typeof ticketStatuses[number]
export type TicketCategory = 'AccountIssues' | 'KYCIssues' | 'ApplicationIssues' | 'PaymentIssues' | 'InvestmentQueries' | 'GeneralSupport'
export type TicketPriority = 'Low' | 'Medium' | 'High' | 'Critical'
export type Sentiment = 'Unavailable' | 'Positive' | 'Neutral' | 'Negative' | 'Mixed' | 'Urgent'

export interface TicketDto {
  id: string
  subject: string
  description: string | null
  category: TicketCategory
  categoryDisplay: string
  priority: TicketPriority
  priorityDisplay: string
  sentiment: Sentiment
  sentimentDisplay: string
  status: TicketStatus
  statusDisplay: string
  createdAt: string
  updatedAt: string | null
  resolvedAt: string | null
  messages: TicketMessageDto[]
  aiSummary: AISummaryDto | null
}

export interface TicketListDto {
  id: string
  subject: string
  category: TicketCategory
  categoryDisplay: string
  priority: TicketPriority
  priorityDisplay: string
  sentiment: Sentiment
  sentimentDisplay: string
  status: TicketStatus
  statusDisplay: string
  createdAt: string
  updatedAt: string | null
}

export interface CreateTicketRequest {
  subject: string
  description?: string
  category: TicketCategory
}

export interface UpdateTicketStatusRequest {
  status: TicketStatus
}

export interface AddMessageRequest {
  content: string
}

export interface AssignTicketRequest {
  assigneeUserId: string
}

export interface TicketMessageDto {
  id: string
  senderUserId: string
  senderEmail: string
  content: string
  isAIDraft: boolean
  sentAt: string
}

export interface AISummaryDto {
  isLocal: boolean
  isOutdated?: boolean
  id: string
  summary: string
  sentimentLabel: string
  sentimentExplanation: string | null
  suggestedResponse: string | null
  generatedAt: string
  nextBestActions: NextBestActionDto[]
}

export interface NextBestActionDto {
  code: string
  policy: string
  source: string
  id: string
  sortOrder: number
  action: string
  reason: string | null
  priority: string
}

export interface SentimentAnalysisDto {
  sentiment: Sentiment
  sentimentDisplay: string
  explanation: string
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

export const ticketApi = {
  createTicket: async (data: CreateTicketRequest): Promise<ApiResponse<TicketDto>> => {
    const response = await axiosInstance.post('/tickets', data)
    return response.data
  },

  getTickets: async (params?: {
    pageNumber?: number
    pageSize?: number
    status?: TicketStatus
  }): Promise<ApiResponse<PagedResult<TicketListDto>>> => {
    const response = await axiosInstance.get('/tickets', { params })
    return response.data
  },

  getTicket: async (ticketId: string): Promise<ApiResponse<TicketDto>> => {
    const response = await axiosInstance.get(`/tickets/${ticketId}`)
    return response.data
  },

  updateTicketStatus: async (ticketId: string, data: UpdateTicketStatusRequest): Promise<ApiResponse<TicketDto>> => {
    const response = await axiosInstance.put(`/tickets/${ticketId}/status`, data)
    return response.data
  },

  addMessage: async (ticketId: string, data: AddMessageRequest): Promise<ApiResponse<TicketMessageDto>> => {
    const response = await axiosInstance.post(`/tickets/${ticketId}/messages`, data)
    return response.data
  },

  assignTicket: async (ticketId: string, data: AssignTicketRequest): Promise<ApiResponse<string>> => {
    const response = await axiosInstance.post(`/tickets/${ticketId}/assign`, data)
    return response.data
  },
}
