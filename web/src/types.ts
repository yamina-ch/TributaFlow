export type Role = 'Citizen' | 'Agent' | 'Supervisor'
export type BillStatus = 'Pending' | 'Paid' | 'Cancelled'
export type DebtPhase = 'Voluntary' | 'Executive' | 'ReducedEnforcement' | 'OrdinaryEnforcement'
export type ClaimStatus = 'Pending' | 'InReview' | 'MissingDocuments' | 'PendingSupervisor' | 'Approved' | 'Rejected' | 'Closed'
export type ClaimCategory = 'DuplicatePayment' | 'NotOwner' | 'WrongAmount' | 'WrongData' | 'Other'
export type DocumentType = 'PaymentReceipt' | 'PropertyDeed' | 'CadastralCertificate' | 'IdDocument' | 'Other'
export type Recommendation = 'RequestDocuments' | 'SendToSupervisor' | 'Reject' | 'ManualReview'

export interface Me { id: number; fullName: string; email: string; role: Role }
export interface Page<T> { items: T[]; total: number; pageNumber: number; pageSize: number }
export interface Quote { phase: DebtPhase; rate: number; principal: number; surcharge: number; total: number; phaseEndsOn: string | null }
export interface Payment { id: number; principal: number; surcharge: number; total: number; paidAt: string }
export interface Bill {
  id: number; billNumber: string; citizen: string; concept: string; fiscalYear: number; amount: number
  dueDate: string; enforcementNotifiedOn: string | null; status: BillStatus; quote: Quote | null; payments: Payment[]
}
export interface ClaimListItem {
  id: number; number: string; subject: string; citizen: string; billNumber: string
  status: ClaimStatus; category: ClaimCategory | null; assignedTo: string | null; createdAt: string
}
export interface AiAction {
  id: number; engine: string; category: ClaimCategory; recommendation: Recommendation; reason: string; draft: string
  toolsUsed: string[]; decision: 'Pending' | 'Approved' | 'Rejected'; decidedBy: string | null; decidedAt: string | null; createdAt: string
}
export interface Claim {
  id: number; number: string; subject: string; body: string; citizen: string; billId: number; billNumber: string; concept: string
  status: ClaimStatus; category: ClaimCategory | null; assignedToId: number | null; assignedTo: string | null; sentById: number | null
  reply: string | null; refundAmount: number | null; createdAt: string; missingDocuments: DocumentType[]
  documents: { id: number; docType: DocumentType; fileName: string; uploadedAt: string }[]
  history: { action: string; actor: string; fromStatus: ClaimStatus | null; toStatus: ClaimStatus; detail: string | null; createdAt: string }[]
  aiActions: AiAction[]
}
export interface Stats {
  debt: { phase: DebtPhase; bills: number; principal: number; surcharge: number }[]
  claims: Record<ClaimStatus, number>; aiApproved: number; aiRejected: number; notNotified: number
}
