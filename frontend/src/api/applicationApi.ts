import axiosInstance from './axiosInstance'

export type ApplicationStatus = 'Draft' | 'Submitted' | 'UnderReview' | 'DocumentsRequested' | 'Approved' | 'Rejected'

export interface ApplicationDto {
  id: string
  referenceNumber: string
  productId: string
  productCode: string
  productDetails: ProductDetails | null
  productName: string
  productCategory: string
  requestedAmount: number
  purpose: string | null
  employmentStatus: string | null
  annualIncome: number | null
  status: ApplicationStatus
  statusDisplay: string
  adminRemarks: string | null
  submittedAt: string | null
  reviewedAt: string | null
  createdAt: string
  updatedAt: string | null
  statusHistory: ApplicationStatusHistoryDto[]
  documents: ApplicationDocumentDto[]
  missingDocuments: string[]
}

export interface ApplicationListDto {
  id: string
  referenceNumber: string
  productName: string
  productCategory: string
  requestedAmount: number
  status: ApplicationStatus
  statusDisplay: string
  adminRemarks: string | null
  submittedAt: string | null
  createdAt: string
}

interface Nominee {
  nomineeName?: string
  nomineeRelationship?: string
}

export interface ProductDetails {
  savingsAccount?: Nominee & {
    accountType?: string
    initialDeposit?: number
    debitCardRequired?: boolean
    chequeBookRequired?: boolean
  }
  personalLoan?: {
    loanAmount?: number
    loanPurpose?: string
    tenureMonths?: number
    existingMonthlyEMI?: number
    employmentDurationMonths?: number
    employerOrBusinessName?: string
  }
  creditCard?: {
    cardType?: string
    requestedCreditLimit?: number
    existingCreditCard?: boolean
    existingCreditLimit?: number
    existingMonthlyEMI?: number
  }
  fixedDeposit?: Nominee & {
    depositAmount?: number
    tenureMonths?: number
    interestPayoutFrequency?: string
    maturityInstruction?: string
  }
  occupation?: string
}

export interface UpdateApplicationRequest {
  productDetails: ProductDetails
}

export interface CreateApplicationRequest extends UpdateApplicationRequest {
  productId: string
}

export interface ReviewApplicationRequest {
  action: 'UnderReview' | 'Approved' | 'Rejected'
  remarks?: string
}

export interface ApplicationStatusHistoryDto {
  id: string
  fromStatus: ApplicationStatus
  fromStatusDisplay: string
  toStatus: ApplicationStatus
  toStatusDisplay: string
  changedByUserId: string
  changedByUserEmail: string
  remarks: string | null
  changedAt: string
}

export interface ApplicationDocumentDto {
  id: string
  documentType: string
  documentTypeDisplay: string
  fileName: string
  verificationStatus: string
  verificationStatusDisplay: string
  uploadedAt: string
  verifiedAt: string | null
  verificationRemarks: string | null
  verifiedByUserEmail: string | null
}

export interface AdminApplicationListDto {
  id: string
  referenceNumber: string
  customerProfileId: string
  customerEmail: string
  customerName: string
  productName: string
  productCategory: string
  requestedAmount: number
  status: ApplicationStatus
  statusDisplay: string
  adminRemarks: string | null
  submittedAt: string | null
  createdAt: string
}

export interface AdminApplicationDetailDto {
  id: string
  referenceNumber: string
  customerProfileId: string
  customerEmail: string
  customerFirstName: string
  customerLastName: string
  customerPhoneNumber: string | null
  customerAddress: string | null
  productId: string
  productCode: string
  productDetails: ProductDetails | null
  productName: string
  productCategory: string
  requestedAmount: number
  purpose: string | null
  employmentStatus: string | null
  annualIncome: number | null
  status: ApplicationStatus
  statusDisplay: string
  adminRemarks: string | null
  submittedAt: string | null
  reviewedAt: string | null
  createdAt: string
  updatedAt: string | null
  statusHistory: ApplicationStatusHistoryDto[]
  documents: ApplicationDocumentDto[]
  canReviewDocuments: boolean
  outstandingDocuments: string[]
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

export const applicationApi = {
  createApplication: async (data: CreateApplicationRequest): Promise<ApiResponse<ApplicationDto>> => {
    const response = await axiosInstance.post('/applications', data)
    return response.data
  },

  getApplications: async (params?: {
    pageNumber?: number
    pageSize?: number
    status?: ApplicationStatus
  }): Promise<ApiResponse<PagedResult<ApplicationListDto>>> => {
    const response = await axiosInstance.get('/applications', { params })
    return response.data
  },

  getApplication: async (applicationId: string): Promise<ApiResponse<ApplicationDto>> => {
    const response = await axiosInstance.get(`/applications/${applicationId}`)
    return response.data
  },

  updateApplication: async (applicationId: string, data: UpdateApplicationRequest): Promise<ApiResponse<ApplicationDto>> => {
    const response = await axiosInstance.put(`/applications/${applicationId}`, data)
    return response.data
  },

  requestSubmissionOtp: async (applicationId: string): Promise<ApiResponse<{ emailSent: boolean }>> =>
    (await axiosInstance.post(`/applications/${applicationId}/submission-otp`)).data,

  submitApplication: async (applicationId: string, code: string): Promise<ApiResponse<ApplicationDto>> => {
    const response = await axiosInstance.post(`/applications/${applicationId}/submit`, { code })
    return response.data
  },

  resubmitApplication: async (applicationId: string): Promise<ApiResponse<ApplicationDto>> => {
    const response = await axiosInstance.post(`/applications/${applicationId}/resubmit`)
    return response.data
  },

  getApplicationHistory: async (applicationId: string): Promise<ApiResponse<ApplicationStatusHistoryDto[]>> => {
    const response = await axiosInstance.get(`/applications/${applicationId}/history`)
    return response.data
  },

  getAllApplications: async (params?: {
    pageNumber?: number
    pageSize?: number
    status?: ApplicationStatus
  }): Promise<ApiResponse<PagedResult<AdminApplicationListDto>>> => {
    const response = await axiosInstance.get('/admin/applications', { params })
    return response.data
  },

  getApplicationDetail: async (applicationId: string): Promise<ApiResponse<AdminApplicationDetailDto>> => {
    const response = await axiosInstance.get(`/admin/applications/${applicationId}`)
    return response.data
  },

  reviewApplication: async (applicationId: string, data: ReviewApplicationRequest): Promise<ApiResponse<AdminApplicationDetailDto>> => {
    const response = await axiosInstance.post(`/admin/applications/${applicationId}/review`, data)
    return response.data
  },
}
