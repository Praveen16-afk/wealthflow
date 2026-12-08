import axiosInstance from './axiosInstance'

export interface AISummaryDto {
  isLocal: boolean
  id: string
  summary: string
  sentimentLabel: string
  sentimentExplanation: string | null
  suggestedResponse: string | null
  generatedAt: string
  nextBestActions: NextBestActionDto[]
}

export interface NextBestActionDto {
  id: string
  sortOrder: number
  action: string
  reason: string | null
  priority: string
}

export interface SentimentAnalysisDto {
  sentiment: string
  sentimentDisplay: string
  explanation: string
}

export interface ApiResponse<T> {
  success: boolean
  message: string
  data: T | null
  errors: string[]
}

export const aiApi = {
  generateSummary: async (ticketId: string): Promise<ApiResponse<AISummaryDto>> => {
    const response = await axiosInstance.post(`/ai/tickets/${ticketId}/summarize`)
    return response.data
  },

  generateSuggestedResponse: async (ticketId: string): Promise<ApiResponse<string>> => {
    const response = await axiosInstance.post(`/ai/tickets/${ticketId}/suggest-response`)
    return response.data
  },

  analyzeSentiment: async (ticketId: string): Promise<ApiResponse<SentimentAnalysisDto>> => {
    const response = await axiosInstance.post(`/ai/tickets/${ticketId}/analyze-sentiment`)
    return response.data
  },

  generateNextActions: async (ticketId: string): Promise<ApiResponse<NextBestActionDto[]>> => {
    const response = await axiosInstance.post(`/ai/tickets/${ticketId}/next-actions`)
    return response.data
  },

  categorizeTicket: async (ticketId: string): Promise<ApiResponse<string>> => {
    const response = await axiosInstance.post(`/ai/tickets/${ticketId}/categorize`)
    return response.data
  },

  recommendPriority: async (ticketId: string): Promise<ApiResponse<string>> => {
    const response = await axiosInstance.post(`/ai/tickets/${ticketId}/recommend-priority`)
    return response.data
  },
}
