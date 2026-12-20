import type { Bill, BillStatus, Claim, ClaimCategory, ClaimListItem, ClaimStatus, DocumentType, Me, Page, Stats } from './types'

export class ApiError extends Error {
  constructor(message: string, public status: number) { super(message) }
}

async function call<T>(path: string, method = 'GET', body?: unknown): Promise<T> {
  const isForm = body instanceof FormData
  let response: Response
  try {
    response = await fetch(`/api${path}`, {
      method,
      headers: body && !isForm ? { 'Content-Type': 'application/json' } : undefined,
      body: isForm ? body : body ? JSON.stringify(body) : undefined,
    })
  } catch {
    throw new ApiError('No hay conexión con el servidor.', 0)
  }
  if (!response.ok) {
    const problem = await response.json().catch(() => null)
    const message = problem?.detail ?? (response.status === 429 ? 'Demasiados intentos. Espera un minuto.' : 'No se ha podido completar la acción.')
    // Session expired: the app goes back to the login screen.
    if (response.status === 401 && !path.startsWith('/auth/')) window.dispatchEvent(new Event('session-expired'))
    throw new ApiError(message, response.status)
  }
  return response.status === 204 ? (undefined as T) : response.json()
}

const query = (values: Record<string, string | number | boolean | undefined>) => {
  const params = new URLSearchParams()
  for (const [key, value] of Object.entries(values)) if (value !== undefined && value !== '') params.set(key, String(value))
  return `?${params}`
}

export const api = {
  me: () => call<Me>('/auth/me'),
  login: (email: string, password: string) => call<Me>('/auth/login', 'POST', { email, password }),
  logout: () => call<void>('/auth/logout', 'POST'),

  bills: (p: { status?: BillStatus; search?: string; page?: number }) => call<Page<Bill>>(`/bills${query(p)}`),
  bill: (id: number) => call<Bill>(`/bills/${id}`),
  pay: (id: number, expectedTotal: number) => call<Bill>(`/bills/${id}/payments`, 'POST', { expectedTotal }),
  notifyOverdue: () => call<{ updated: number }>('/bills/notify-overdue', 'POST'),

  claims: (p: { status?: ClaimStatus; mine?: boolean; page?: number }) => call<Page<ClaimListItem>>(`/claims${query(p)}`),
  claim: (id: number) => call<Claim>(`/claims/${id}`),
  createClaim: (billId: number, subject: string, body: string) => call<Claim>('/claims', 'POST', { billId, subject, body }),
  assign: (id: number) => call<Claim>(`/claims/${id}/assign`, 'POST'),
  classify: (id: number, category: ClaimCategory) => call<Claim>(`/claims/${id}/classify`, 'POST', { category }),
  reply: (id: number, action: 'request-documents' | 'send-to-supervisor' | 'reject', reply: string) =>
    call<Claim>(`/claims/${id}/${action}`, 'POST', { reply }),
  approve: (id: number, reply: string) => call<Claim>(`/claims/${id}/approve`, 'POST', { reply }),
  close: (id: number) => call<Claim>(`/claims/${id}/close`, 'POST'),
  analyze: (id: number) => call<Claim>(`/claims/${id}/ai/analyze`, 'POST'),
  decide: (id: number, actionId: number, approve: boolean, draft?: string) =>
    call<Claim>(`/claims/${id}/ai/${actionId}/decision`, 'POST', { approve, draft }),
  upload: (id: number, docType: DocumentType, file: File) => {
    const form = new FormData()
    form.set('docType', docType)
    form.set('file', file)
    return call<Claim>(`/claims/${id}/documents`, 'POST', form)
  },

  stats: () => call<Stats>('/stats'),
}
