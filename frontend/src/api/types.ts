export interface FieldError {
  field: string
  message: string
}

export interface PageMeta {
  total: number
  page: number
  perPage: number
  totalPages: number
}

export interface ApiResult<T> {
  data: T
  message: string
  meta?: PageMeta
}

export type ApiEnvelope<T> =
  | (ApiResult<T> & { success: true })
  | {
      success: false
      error: { code: string; message: string; details?: FieldError[] }
    }

export type Role = 'FrontDesk' | 'Technician' | 'Manager'
export type CaseType = 'Repair' | 'Warranty' | 'Return'
export type CaseStatus =
  | 'Received'
  | 'Diagnosing'
  | 'AwaitingParts'
  | 'InRepair'
  | 'ReadyForPickup'
  | 'Closed'
export type CaseOutcome = 'Repaired' | 'Replaced' | 'ReturnApproved' | 'RequestRejected'
export type DeviceCategory =
  | 'Laptop'
  | 'Smartphone'
  | 'Tablet'
  | 'Desktop'
  | 'Headphones'
  | 'Smartwatch'
  | 'Other'
export type ReviewDecision = 'Approved' | 'Rejected'
export type FlagReason =
  | 'COST_BELOW_RANGE'
  | 'COST_ABOVE_RANGE'
  | 'DAYS_BELOW_RANGE'
  | 'DAYS_ABOVE_RANGE'

export interface PersonRef {
  id: string
  name: string
}

export interface UserResponse extends PersonRef {
  email: string
  role: Role
}

export interface LoginRequest {
  email: string
  password: string
}

export interface LoginResponse {
  token: string
  expiresAt: string
  user: UserResponse
}

export interface CustomerRequest {
  name: string
  phone: string
  email?: string | null
}

export interface CustomerResponse extends CustomerRequest {
  email: string | null
}

export interface CaseRequest {
  caseType: CaseType
  customer: CustomerRequest
  deviceCategory: DeviceCategory
  device: string
  issueDescription: string
  assignedTechnicianId?: string | null
}

export interface CaseFilters {
  status?: CaseStatus
  q?: string
  trackingCode?: string
  assignedToMe?: boolean
  page?: number
  perPage?: number
}

export interface CaseSummaryResponse {
  id: string
  trackingCode: string
  caseType: CaseType
  status: CaseStatus
  customer: CustomerResponse
  deviceCategory: DeviceCategory
  device: string
  assignedTechnician: PersonRef | null
  createdAt: string
  updatedAt: string | null
  estimatedCompletionDate: string | null
  isOverdue: boolean
  needsReview: boolean
}

export interface ChangeStatusRequest {
  status: Exclude<CaseStatus, 'Closed'>
  note?: string | null
}

export interface CloseCaseRequest {
  outcome: CaseOutcome
  completedAt?: string | null
}

export interface StatusChangeResponse {
  status: CaseStatus
  note: string | null
  changedBy: PersonRef
  changedAt: string
}

export interface EvidenceResponse {
  id: string
  fileName: string
  contentType: string
  sizeBytes: number
  note: string | null
  uploadedBy: PersonRef
  uploadedAt: string
}

export interface AssessmentRequest {
  diagnosis: string
  repairNotes?: string | null
  partsNeeded?: string[] | null
  partsAvailable: boolean
  estimatedCost: number
  estimatedDays: number
  estimatedCompletionDate?: string | null
  explanation?: string | null
}

export interface AssessmentResponse {
  diagnosis: string
  repairNotes: string
  partsNeeded: string[]
  partsAvailable: boolean
  estimatedCost: number
  estimatedDays: number
  explanation: string | null
  flagged: boolean
  flagReasons: FlagReason[]
  assessedBy: PersonRef
  assessedAt: string
}

export interface AiPredictionResponse {
  costLow: number
  costHigh: number
  daysLow: number
  daysHigh: number
  currency: string
  modelVersion: string
  predictedAt: string
}

export interface ReviewRequest {
  decision: ReviewDecision
  note: string
}

export interface ReviewResponse extends ReviewRequest {
  reviewedBy: PersonRef
  reviewedAt: string
}

export interface CaseResponse extends CaseSummaryResponse {
  issueDescription: string
  createdBy: PersonRef
  completedAt: string | null
  closedAt: string | null
  outcome: CaseOutcome | null
  assessment: AssessmentResponse | null
  aiPrediction: AiPredictionResponse | null
  review: ReviewResponse | null
  statusHistory: StatusChangeResponse[]
}

export interface DashboardResponse {
  counts: {
    open: number
    overdue: number
    needsReview: number
    byStatus: Record<CaseStatus, number>
  }
  overdue: CaseSummaryResponse[]
  needsReview: CaseSummaryResponse[]
  recent: CaseSummaryResponse[]
}

export interface PublicTrackingResponse {
  trackingCode: string
  caseType: CaseType
  device: string
  status: CaseStatus
  createdAt: string
  estimatedCompletionDate?: string
  estimatedCost?: number
  outcome?: CaseOutcome
  closedAt?: string
  statusHistory: { status: CaseStatus; at: string }[]
}
