import axiosInstance from './axiosInstance'

export interface ProfileDto {
  userId: string
  email: string
  firstName: string
  lastName: string
  phoneNumber: string | null
  dateOfBirth: string | null
  addressLine1: string | null
  addressLine2: string | null
  city: string | null
  state: string | null
  postalCode: string | null
  country: string | null
  employmentStatus: string | null
  annualIncome: number | null
  createdAt: string
  updatedAt: string | null
  isComplete: boolean
}

export interface CreateProfileRequest {
  firstName: string
  lastName: string
  phoneNumber?: string
  dateOfBirth?: string
  addressLine1?: string
  addressLine2?: string
  city?: string
  state?: string
  postalCode?: string
  country?: string
  employmentStatus?: string
  annualIncome?: number
}

export interface UpdateProfileRequest {
  firstName: string
  lastName: string
  phoneNumber?: string
  dateOfBirth?: string
  addressLine1?: string
  addressLine2?: string
  city?: string
  state?: string
  postalCode?: string
  country?: string
  employmentStatus?: string
  annualIncome?: number
}

export interface AdminProfileListItemDto {
  userId: string
  email: string
  firstName: string
  lastName: string
  phoneNumber: string | null
  city: string | null
  state: string | null
  createdAt: string
  isComplete: boolean
}

export interface AdminProfileDetailDto {
  userId: string
  email: string
  firstName: string
  lastName: string
  phoneNumber: string | null
  dateOfBirth: string | null
  addressLine1: string | null
  addressLine2: string | null
  city: string | null
  state: string | null
  postalCode: string | null
  country: string | null
  employmentStatus: string | null
  annualIncome: number | null
  createdAt: string
  updatedAt: string | null
  applicationCount: number
  documentCount: number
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

export const profileApi = {
  createProfile: async (data: CreateProfileRequest): Promise<ApiResponse<ProfileDto>> => {
    const response = await axiosInstance.post('/profile', data)
    return response.data
  },

  getProfile: async (): Promise<ApiResponse<ProfileDto>> => {
    const response = await axiosInstance.get('/profile')
    return response.data
  },

  updateProfile: async (data: UpdateProfileRequest): Promise<ApiResponse<ProfileDto>> => {
    const response = await axiosInstance.put('/profile', data)
    return response.data
  },

  getAllProfiles: async (pageNumber = 1, pageSize = 20): Promise<ApiResponse<PagedResult<AdminProfileListItemDto>>> => {
    const response = await axiosInstance.get('/admin/profiles', { params: { pageNumber, pageSize } })
    return response.data
  },

  getProfileDetail: async (userId: string): Promise<ApiResponse<AdminProfileDetailDto>> => {
    const response = await axiosInstance.get(`/admin/profiles/${userId}`)
    return response.data
  },
}