import { useCallback, useEffect, useRef, useState, type ReactNode } from 'react'
import type { BillStatus, ClaimStatus } from './types'
import { billStatus, claimStatus } from './text'

/** Loads data and remembers loading and error states. */
export function useLoad<T>(load: () => Promise<T>, deps: unknown[]) {
  const [data, setData] = useState<T>()
  const [error, setError] = useState('')
  const last = useRef(0)
  // eslint-disable-next-line react-hooks/exhaustive-deps
  const reload = useCallback(() => {
    const id = ++last.current // an old answer must not replace a newer one
    setError('')
    load().then(
      (value) => { if (id === last.current) setData(value) },
      (e: Error) => { if (id === last.current) setError(e.message) },
    )
  }, deps)
  useEffect(reload, [reload])
  return { data, setData, error, reload }
}

/** Runs a button action: blocks double clicks and shows the error. */
export function useAction() {
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const run = async (action: () => Promise<unknown>) => {
    if (busy) return
    setBusy(true)
    setError('')
    try { await action() } catch (e) { setError((e as Error).message) } finally { setBusy(false) }
  }
  return { busy, error, run }
}

export const ErrorText = ({ children }: { children: ReactNode }) => (children ? <p className="error" role="alert">{children}</p> : null)

export function Loading({ error, retry }: { error: string; retry: () => void }) {
  if (!error) return <p className="muted" role="status">Cargando…</p>
  return <div><ErrorText>{error}</ErrorText><button className="button" onClick={retry}>Reintentar</button></div>
}

const tones: Record<ClaimStatus | BillStatus, string> = {
  Pending: 'wait', InReview: 'work', MissingDocuments: 'warn', PendingSupervisor: 'work', Approved: 'good', Rejected: 'bad', Closed: 'off', Paid: 'good', Cancelled: 'off',
}
export const ClaimTag = ({ status }: { status: ClaimStatus }) => <span className={`tag ${tones[status]}`}>{claimStatus[status]}</span>
export const BillTag = ({ status }: { status: BillStatus }) => <span className={`tag ${tones[status]}`}>{billStatus[status]}</span>

export function Pager({ page, total, size, onChange }: { page: number; total: number; size: number; onChange: (page: number) => void }) {
  const pages = Math.ceil(total / size)
  if (pages <= 1) return null
  return (
    <nav className="pager" aria-label="Páginas">
      <button className="button" disabled={page === 1} onClick={() => onChange(page - 1)}>Anterior</button>
      <span>Página {page} de {pages}</span>
      <button className="button" disabled={page === pages} onClick={() => onChange(page + 1)}>Siguiente</button>
    </nav>
  )
}
