import axiosInstance from './axiosInstance'

export interface ProductDto {
  id: string
  name: string
  code: string
  description: string | null
  category: string
  minAmount: number | null
  maxAmount: number | null
  interestRate: number | null
  riskLevel: string | null
  eligibilityRequirements: string | null
  isActive: boolean
  createdAt: string
}

export interface ProductListDto {
  id: string
  name: string
  code: string
  category: string
  minAmount: number | null
  maxAmount: number | null
  interestRate: number | null
  riskLevel: string | null
  isActive: boolean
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

export const productApi = {
  getProducts: async (params?: {
    pageNumber?: number
    pageSize?: number
    category?: string
    search?: string
  }): Promise<ApiResponse<PagedResult<ProductListDto>>> => {
    const response = await axiosInstance.get('/products', { params })
    return response.data
  },

  getProduct: async (productId: string): Promise<ApiResponse<ProductDto>> => {
    const response = await axiosInstance.get(`/products/${productId}`)
    return response.data
  },
}