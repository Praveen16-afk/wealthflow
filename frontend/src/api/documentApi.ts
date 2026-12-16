import axiosInstance from './axiosInstance'

export type DocumentType = 'GovernmentId' | 'AddressProof' | 'IncomeProof' | 'Other'
export type DocumentVerificationStatus = 'Pending' | 'Verified' | 'Rejected'

export interface DocumentDto {
  id: string
  applicationId: string
  documentType: DocumentType
  documentTypeDisplay: string
  fileName: string
  contentType: string
  fileSizeBytes: number
  verificationStatus: DocumentVerificationStatus
  verificationStatusDisplay: string
  verificationRemarks: string | null
  uploadedAt: string
  verifiedAt: string | null
}

export interface UploadDocumentRequest {
  applicationId: string
  documentType: DocumentType
  file: File
}

export interface VerifyDocumentRequest {
  verificationStatus: 'Verified' | 'Rejected'
  remarks?: string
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

export const documentApi = {
  uploadDocument: async (applicationId: string, data: FormData): Promise<ApiResponse<DocumentDto>> => {
    const response = await axiosInstance.post(`/applications/${applicationId}/documents`, data, {
      headers: { 'Content-Type': 'multipart/form-data' },
    })
    return response.data
  },

  deleteDocument: async (applicationId: string, documentId: string): Promise<void> => {
    await axiosInstance.delete(`/applications/${applicationId}/documents/${documentId}`)
  },

  getDocuments: async (
    applicationId: string,
    pageNumber = 1,
    pageSize = 20
  ): Promise<ApiResponse<PagedResult<DocumentDto>>> => {
    const response = await axiosInstance.get(`/applications/${applicationId}/documents`, {
      params: { pageNumber, pageSize },
    })
    return response.data
  },

  downloadDocument: async (applicationId: string, documentId: string): Promise<Blob> => {
    const response = await axiosInstance.get(`/applications/${applicationId}/documents/${documentId}/download`, {
      responseType: 'blob',
    })
    return response.data
  },

  verifyDocument: async (documentId: string, data: VerifyDocumentRequest): Promise<ApiResponse<DocumentDto>> => {
    const response = await axiosInstance.post(`/admin/documents/${documentId}/verify`, data)
    return response.data
  },
}
