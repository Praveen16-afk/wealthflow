import axiosInstance from './axiosInstance'

export interface RegisterRequest {
  email: string
  password: string
  confirmPassword: string
  captchaToken: string
}

export type SignInRole = 'Customer' | 'Admin' | 'SupportAgent'

export interface LoginRequest {
  email: string
  password: string
  role: SignInRole
  captchaToken: string
}

export interface EmailVerificationPending {
  challengeId: string
  emailSent: boolean
}

export interface RefreshTokenRequest {
  refreshToken: string
}

export interface RevokeTokenRequest {
  refreshToken?: string
}

export interface AuthResponse {
  userId: string
  email: string
  roles: string[]
  accessToken: string
  refreshToken: string
  expiresAtUtc: string
}

export interface UserResponse {
  userId: string
  email: string
  roles: string[]
  createdAt: string
  lastLoginAt: string | null
}

export interface ApiResponse<T> {
  success: boolean
  message: string
  data: T | null
  errors: string[]
}

export const authApi = {
  register: async (data: RegisterRequest): Promise<ApiResponse<EmailVerificationPending>> => {
    const response = await axiosInstance.post('/auth/register', data)
    return response.data
  },

  verifyEmail: async (challengeId: string, code: string): Promise<ApiResponse<string>> =>
    (await axiosInstance.post('/auth/verify-email', { challengeId, code })).data,

  resendOtp: async (challengeId: string): Promise<ApiResponse<string>> =>
    (await axiosInstance.post('/auth/resend-otp', { challengeId })).data,

  login: async (data: LoginRequest): Promise<ApiResponse<AuthResponse>> => {
    const response = await axiosInstance.post('/auth/login', data)
    return response.data
  },

  refreshToken: async (data: RefreshTokenRequest): Promise<ApiResponse<AuthResponse>> => {
    const response = await axiosInstance.post('/auth/refresh', data)
    return response.data
  },

  revokeToken: async (data?: RevokeTokenRequest): Promise<ApiResponse<string>> => {
    const response = await axiosInstance.post('/auth/revoke', data)
    return response.data
  },

  getCurrentUser: async (): Promise<ApiResponse<UserResponse>> => {
    const response = await axiosInstance.get('/auth/me')
    return response.data
  },
}
