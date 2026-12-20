import { useState, type FormEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { api } from '../api'
import { date, dateTime, money, phases } from '../text'
import type { DebtPhase, Me } from '../types'
import { BillTag, ErrorText, Loading, useAction, useLoad } from '../ui'

const steps: [DebtPhase, string][] = [['Voluntary', '0 %'], ['Executive', '5 %'], ['ReducedEnforcement', '10 %'], ['OrdinaryEnforcement', '20 %']]

export function BillDetail({ me }: { me: Me }) {
  const id = Number(useParams().id)
  const { data: bill, setData, error, reload } = useLoad(() => api.bill(id), [id])
  const pay = useAction()
  const [confirming, setConfirming] = useState(false)
  if (!bill || error) return <Loading error={error} retry={reload} />

  const quote = bill.quote
  const citizen = me.role === 'Citizen'
  const current = steps.findIndex(([phase]) => phase === quote?.phase)

  return (
    <>
      <Link to="/recibos" className="back">Volver a recibos</Link>
      <div className="two">
        <article className="slip">
          <header className="slip-head"><div><h1>{bill.concept}</h1><p className="muted">{bill.billNumber} · {bill.citizen}</p></div><BillTag status={bill.status} /></header>

          {quote && (
            <ol className="scale" aria-label="Recargo según la fase">
              {steps.map(([phase, rate], i) => (
                <li key={phase} className={i === current ? 'now' : i < current ? 'past' : ''} aria-current={i === current ? 'step' : undefined}>
                  <strong>{rate}</strong><span>{phases[phase]}</span>
                </li>
              ))}
            </ol>
          )}

          <dl className="lines">
            <div><dt>Importe</dt><dd>{money(bill.amount)}</dd></div>
            {quote && quote.surcharge > 0 && <div><dt>Recargo del {quote.rate * 100} %</dt><dd>{money(quote.surcharge)}</dd></div>}
            {quote && <div className="total"><dt>Total hoy</dt><dd>{money(quote.total)}</dd></div>}
          </dl>
          <p className="muted">
            Fin del plazo sin recargo: {date(bill.dueDate)}.
            {bill.enforcementNotifiedOn && ` Apremio notificado: ${date(bill.enforcementNotifiedOn)}.`}
            {quote?.phase === 'ReducedEnforcement' && quote.phaseEndsOn && ` Desde el día siguiente al ${date(quote.phaseEndsOn)}, el recargo será del 20 %.`}
          </p>

          {citizen && quote && (confirming ? (
            <div className="confirm">
              <p>Vas a pagar <strong>{money(quote.total)}</strong>. Es una simulación: no se mueve dinero real.</p>
              <ErrorText>{pay.error}</ErrorText>
              <div className="row">
                <button className="button primary" disabled={pay.busy} onClick={() => pay.run(async () => { setData(await api.pay(bill.id, quote.total)); setConfirming(false) })}>{pay.busy ? 'Pagando…' : `Pagar ${money(quote.total)}`}</button>
                <button className="button" onClick={() => { setConfirming(false); reload() }}>Cancelar</button>
              </div>
            </div>
          ) : <button className="button primary" onClick={() => setConfirming(true)}>Pagar recibo</button>)}

          {bill.payments.length > 0 && (
            <section><h2>Pagos</h2>
              <dl className="lines">{bill.payments.map((p) => <div key={p.id}><dt>{dateTime(p.paidAt)}</dt><dd>{money(p.total)}</dd></div>)}</dl>
              {bill.payments.length > 1 && <p className="note">Este recibo tiene más de un pago.</p>}
            </section>
          )}
        </article>
        {citizen && bill.status !== 'Cancelled' && <ClaimForm billId={bill.id} />}
      </div>
    </>
  )
}

function ClaimForm({ billId }: { billId: number }) {
  const navigate = useNavigate()
  const { busy, error, run } = useAction()
  const [subject, setSubject] = useState('')
  const [body, setBody] = useState('')
  const submit = (e: FormEvent) => {
    e.preventDefault()
    void run(async () => navigate(`/reclamaciones/${(await api.createClaim(billId, subject, body)).id}`))
  }
  return (
    <form className="side" onSubmit={submit}>
      <h2>¿Algo está mal?</h2>
      <p className="muted">Explica el problema. Después podrás añadir documentos.</p>
      <label>Asunto<input required maxLength={200} value={subject} onChange={(e) => setSubject(e.target.value)} /></label>
      <label>Qué ha pasado<textarea required maxLength={2000} rows={5} value={body} onChange={(e) => setBody(e.target.value)} /></label>
      <ErrorText>{error}</ErrorText>
      <button className="button" disabled={busy}>{busy ? 'Enviando…' : 'Enviar reclamación'}</button>
    </form>
  )
}
