import type { BillStatus, ClaimCategory, ClaimStatus, DebtPhase, DocumentType, Recommendation, Role } from './types'

export const roles: Record<Role, string> = { Citizen: 'Ciudadanía', Agent: 'Agente', Supervisor: 'Supervisor' }
export const billStatus: Record<BillStatus, string> = { Pending: 'Pendiente', Paid: 'Pagado', Cancelled: 'Anulado' }
export const phases: Record<DebtPhase, string> = {
  Voluntary: 'En plazo', Executive: 'Recargo ejecutivo', ReducedEnforcement: 'Apremio reducido', OrdinaryEnforcement: 'Apremio ordinario',
}
export const claimStatus: Record<ClaimStatus, string> = {
  Pending: 'Pendiente', InReview: 'En revisión', MissingDocuments: 'Falta documentación', PendingSupervisor: 'Espera al supervisor',
  Approved: 'Aprobada', Rejected: 'Rechazada', Closed: 'Cerrada',
}
export const categories: Record<ClaimCategory, string> = {
  DuplicatePayment: 'Pago duplicado', NotOwner: 'No es el titular', WrongAmount: 'Importe incorrecto', WrongData: 'Datos incorrectos', Other: 'Otro motivo',
}
export const documents: Record<DocumentType, string> = {
  PaymentReceipt: 'Justificante de pago', PropertyDeed: 'Escritura o contrato de venta', CadastralCertificate: 'Certificado catastral',
  IdDocument: 'Documento de identidad', Other: 'Otro documento',
}
export const recommendations: Record<Recommendation, string> = {
  RequestDocuments: 'Pedir documentación', SendToSupervisor: 'Enviar al supervisor', Reject: 'Rechazar', ManualReview: 'Revisar a mano',
}

const euro = new Intl.NumberFormat('es-ES', { style: 'currency', currency: 'EUR', useGrouping: true })
const day = new Intl.DateTimeFormat('es-ES', { day: 'numeric', month: 'short', year: 'numeric' })
const moment = new Intl.DateTimeFormat('es-ES', { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' })

export const money = (value: number) => euro.format(value)
/** "2026-05-20" is a day, not a moment: noon avoids time zone surprises. */
export const date = (value: string) => day.format(new Date(value.length === 10 ? `${value}T12:00` : value))
export const dateTime = (value: string) => moment.format(new Date(value))
