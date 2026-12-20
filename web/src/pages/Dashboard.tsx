import { useState } from 'react'
import { api } from '../api'
import { claimStatus, money, phases } from '../text'
import type { ClaimStatus } from '../types'
import { ErrorText, Loading, useAction, useLoad } from '../ui'

export function Dashboard() {
  const { data, error, reload } = useLoad(api.stats, [])
  const batch = useAction()
  const [result, setResult] = useState('')
  if (!data || error) return <Loading error={error} retry={reload} />
  const total = data.debt.reduce((sum, d) => sum + d.principal + d.surcharge, 0)
  const decided = data.aiApproved + data.aiRejected

  return (
    <>
      <h1>Panel de recaudación</h1>
      <p className="lead"><strong>{money(total)}</strong> por cobrar hoy, con recargos incluidos.</p>
      <div className="two">
        <section><h2>Deuda por fase</h2>
          <div className="table-wrap"><table>
            <thead><tr><th>Fase</th><th className="num">Recibos</th><th className="num">Importe</th><th className="num">Recargo</th></tr></thead>
            <tbody>{data.debt.map((d) => (
              <tr key={d.phase}><td><span className={`tag phase-${d.phase}`}>{phases[d.phase]}</span></td><td className="num">{d.bills}</td><td className="num">{money(d.principal)}</td><td className="num">{money(d.surcharge)}</td></tr>
            ))}</tbody>
          </table></div>
          <div className="batch">
            <p>{data.notNotified === 0 ? 'No hay recibos vencidos sin notificar.' : `${data.notNotified} ${data.notNotified === 1 ? 'recibo vencido' : 'recibos vencidos'} sin notificar. Al notificar, el recargo pasa del 5 % al 10 %.`}</p>
            <button className="button primary" disabled={batch.busy || data.notNotified === 0} onClick={() => batch.run(async () => {
              const { updated } = await api.notifyOverdue()
              setResult(updated === 1 ? '1 recibo notificado.' : `${updated} recibos notificados.`)
              reload()
            })}>Notificar recibos vencidos</button>
            <ErrorText>{batch.error}</ErrorText>
            {result && <p role="status" className="note good">{result}</p>}
          </div>
        </section>
        <aside className="stack">
          <section><h2>Reclamaciones</h2>
            <dl className="lines">{Object.entries(data.claims).map(([status, count]) => <div key={status}><dt>{claimStatus[status as ClaimStatus]}</dt><dd>{count}</dd></div>)}</dl>
          </section>
          <section><h2>Propuestas del asistente</h2>
            <p>{decided === 0 ? 'Todavía no hay decisiones.' : `El equipo ha aprobado ${data.aiApproved} de ${decided}.`}</p>
          </section>
        </aside>
      </div>
    </>
  )
}
