import { useRef, useState, type FormEvent } from 'react'
import { Link, useParams } from 'react-router-dom'
import { api } from '../api'
import { categories, date, dateTime, documents, money, recommendations } from '../text'
import type { AiAction, Claim, ClaimCategory, DocumentType, Me } from '../types'
import { ClaimTag, ErrorText, Loading, useAction, useLoad } from '../ui'

type Props = { claim: Claim; me: Me; onChange: (claim: Claim) => void }

export function ClaimDetail({ me }: { me: Me }) {
  const id = Number(useParams().id)
  const { data: claim, setData, error, reload } = useLoad(() => api.claim(id), [id])
  if (!claim || error) return <Loading error={error} retry={reload} />
  const staff = me.role !== 'Citizen'
  const working = staff && claim.status === 'InReview' && claim.assignedToId === me.id

  return (
    <>
      <Link to="/reclamaciones" className="back">Volver a reclamaciones</Link>
      <div className="title"><h1>{claim.subject}</h1><ClaimTag status={claim.status} /></div>
      <p className="muted">{claim.number} · {claim.citizen} · {date(claim.createdAt)} · <Link to={`/recibos/${claim.billId}`}>{claim.concept}</Link></p>
      <div className="two">
        <div className="stack">
          <section><h2>Qué cuenta {staff ? 'el ciudadano' : 'tu reclamación'}</h2><p className="quote">{claim.body}</p></section>
          {claim.reply && <section><h2>{staff && claim.status === 'PendingSupervisor' ? 'Respuesta propuesta' : 'Respuesta del ayuntamiento'}</h2><p className="quote reply">{claim.reply}</p></section>}
          {claim.refundAmount !== null && <p className="note good">Devolución aprobada: <strong>{money(claim.refundAmount)}</strong></p>}
          {working && <AiPanel claim={claim} me={me} onChange={setData} />}
          <StaffActions key={claim.status} claim={claim} me={me} onChange={setData} />
        </div>
        <aside className="stack">
          <Documents claim={claim} me={me} onChange={setData} />
          <section><h2>Historial</h2>
            <ol className="history">
              {claim.history.map((h, i) => <li key={i}><strong>{h.action}</strong>{h.detail && <span>{h.action === 'Categoría cambiada' ? categories[h.detail as ClaimCategory] ?? h.detail : h.detail}</span>}<small>{h.actor}, {dateTime(h.createdAt)}</small></li>)}
            </ol>
          </section>
        </aside>
      </div>
    </>
  )
}

function AiPanel({ claim, onChange }: Props) {
  const { busy, error, run } = useAction()
  const pending = claim.aiActions.find((a) => a.decision === 'Pending')
  return (
    <section className="ai">
      <h2>Asistente</h2>
      {pending ? <Proposal key={pending.id} claim={claim} action={pending} onChange={onChange} /> : (
        <>
          <p>Lee la reclamación, consulta el recibo y propone el siguiente paso. Tú decides.</p>
          <ErrorText>{error}</ErrorText>
          <button className="button" disabled={busy} onClick={() => run(async () => onChange(await api.analyze(claim.id)))}>{busy ? 'Analizando…' : 'Analizar reclamación'}</button>
        </>
      )}
    </section>
  )
}

function Proposal({ claim, action, onChange }: { claim: Claim; action: AiAction; onChange: (claim: Claim) => void }) {
  const [draft, setDraft] = useState(action.draft)
  const { busy, error, run } = useAction()
  const decide = (approve: boolean) => run(async () => onChange(await api.decide(claim.id, action.id, approve, draft)))
  return (
    <>
      <dl className="facts">
        <div><dt>Categoría</dt><dd>{categories[action.category]}</dd></div>
        <div><dt>Siguiente paso</dt><dd>{recommendations[action.recommendation]}</dd></div>
        <div><dt>Motivo</dt><dd>{action.reason}</dd></div>
        <div><dt>Motor</dt><dd>{action.engine}</dd></div>
      </dl>
      {action.recommendation !== 'ManualReview' && <label>Respuesta para el ciudadano (puedes cambiarla)<textarea rows={8} maxLength={2000} value={draft} onChange={(e) => setDraft(e.target.value)} /></label>}
      <ErrorText>{error}</ErrorText>
      <div className="row">
        <button className="button primary" disabled={busy} onClick={() => decide(true)}>{action.recommendation === 'ManualReview' ? 'Aceptar categoría' : 'Aprobar y aplicar'}</button>
        <button className="button" disabled={busy} onClick={() => decide(false)}>Rechazar propuesta</button>
      </div>
    </>
  )
}

function StaffActions({ claim, me, onChange }: Props) {
  const { busy, error, run } = useAction()
  const [reply, setReply] = useState('')
  if (me.role === 'Citizen') return null
  const act = (call: () => Promise<Claim>) => () => run(async () => onChange(await call()))
  const working = claim.status === 'InReview' && claim.assignedToId === me.id
  const deciding = claim.status === 'PendingSupervisor' && me.role === 'Supervisor'

  if (claim.status === 'Pending')
    return <section><button className="button primary" disabled={busy} onClick={act(() => api.assign(claim.id))}>Asignarme este expediente</button><ErrorText>{error}</ErrorText></section>
  if (claim.status === 'Approved' || claim.status === 'Rejected')
    return <section><button className="button" disabled={busy} onClick={act(() => api.close(claim.id))}>Cerrar expediente</button><ErrorText>{error}</ErrorText></section>
  if (!working && !deciding) {
    const text = claim.status === 'InReview' ? `Lo está revisando ${claim.assignedTo}.`
      : claim.status === 'MissingDocuments' ? 'Esperando documentos del ciudadano.'
      : claim.status === 'PendingSupervisor' ? 'Esperando la decisión de un supervisor.' : 'Este expediente está cerrado y no se puede cambiar.'
    return <p className="note">{text}</p>
  }

  const replyBox = <label>Respuesta para el ciudadano<textarea rows={4} maxLength={2000} value={reply} onChange={(e) => setReply(e.target.value)} /></label>
  const noReply = reply.trim() === ''
  return (
    <section><h2>{deciding ? 'Decisión del supervisor' : 'Gestionar a mano'}</h2>
      {working && (
        <label>Categoría
          <select value={claim.category ?? ''} disabled={busy} onChange={(e) => act(() => api.classify(claim.id, e.target.value as ClaimCategory))()}>
            <option value="" disabled>Elige una categoría</option>
            {Object.entries(categories).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
          </select>
        </label>
      )}
      {deciding && claim.sentById === me.id && <p className="note">Has enviado tú este expediente. Lo debe aprobar otro supervisor.</p>}
      {replyBox}
      <p className="hint">{deciding ? 'Para rechazar, escribe el motivo. Para aprobar es opcional: si no escribes nada, se envía un texto con el importe calculado.' : 'Escribe una respuesta para activar los botones.'}</p>
      <ErrorText>{error}</ErrorText>
      <div className="row">
        {deciding && <button className="button primary" disabled={busy || claim.sentById === me.id} onClick={act(() => api.approve(claim.id, reply))}>Aprobar</button>}
        {working && (claim.missingDocuments.length > 0
          ? <button className="button primary" disabled={busy || noReply} onClick={act(() => api.reply(claim.id, 'request-documents', reply))}>Pedir documentación</button>
          : <button className="button primary" disabled={busy || noReply || !claim.category} onClick={act(() => api.reply(claim.id, 'send-to-supervisor', reply))}>Enviar al supervisor</button>)}
        <button className="button danger" disabled={busy || noReply} onClick={act(() => api.reply(claim.id, 'reject', reply))}>Rechazar</button>
      </div>
    </section>
  )
}

function Documents({ claim, me, onChange }: Props) {
  const { busy, error, run } = useAction()
  const input = useRef<HTMLInputElement>(null)
  const [type, setType] = useState<DocumentType>(claim.missingDocuments[0] ?? 'PaymentReceipt')
  const canUpload = me.role === 'Citizen' && ['Pending', 'InReview', 'MissingDocuments'].includes(claim.status)
  const submit = (e: FormEvent) => {
    e.preventDefault()
    const file = input.current?.files?.[0]
    if (file) void run(async () => { onChange(await api.upload(claim.id, type, file)); if (input.current) input.current.value = '' })
  }
  return (
    <section><h2>Documentos</h2>
      {claim.missingDocuments.length > 0 && <p className="note warn">Falta: {claim.missingDocuments.map((d) => documents[d]).join(', ')}</p>}
      {claim.documents.length === 0 ? <p className="muted">Todavía no hay documentos.</p> : (
        <ul className="files">{claim.documents.map((d) => <li key={d.id}><a href={`/api/claims/${claim.id}/documents/${d.id}`}>{d.fileName}</a><small>{documents[d.docType]}</small></li>)}</ul>
      )}
      {canUpload && (
        <form onSubmit={submit}>
          <label>Tipo<select value={type} onChange={(e) => setType(e.target.value as DocumentType)}>{Object.entries(documents).map(([value, label]) => <option key={value} value={value}>{label}</option>)}</select></label>
          <label>Archivo (PDF, PNG o JPG, máximo 5 MB)<input ref={input} type="file" required accept=".pdf,.png,.jpg,.jpeg" /></label>
          <ErrorText>{error}</ErrorText>
          <button className="button" disabled={busy}>{busy ? 'Subiendo…' : 'Añadir documento'}</button>
        </form>
      )}
    </section>
  )
}
