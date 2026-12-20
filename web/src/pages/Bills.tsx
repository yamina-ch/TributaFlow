import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api'
import { billStatus, date, money, phases } from '../text'
import type { BillStatus, Me } from '../types'
import { BillTag, Loading, Pager, useLoad } from '../ui'

export function Bills({ me }: { me: Me }) {
  const [status, setStatus] = useState<BillStatus | ''>('')
  const [text, setText] = useState('')
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  // Wait until the person stops typing before calling the API.
  useEffect(() => { const t = setTimeout(() => { setSearch(text); setPage(1) }, 300); return () => clearTimeout(t) }, [text])
  const { data, error, reload } = useLoad(() => api.bills({ status: status || undefined, search, page }), [status, search, page])
  const staff = me.role !== 'Citizen'

  return (
    <>
      <h1>{staff ? 'Recibos' : 'Mis recibos'}</h1>
      <div className="filters">
        <label>Buscar<input type="search" value={text} onChange={(e) => setText(e.target.value)} placeholder={staff ? 'Número, concepto o persona' : 'Número o concepto'} /></label>
        <label>Estado
          <select value={status} onChange={(e) => { setStatus(e.target.value as BillStatus | ''); setPage(1) }}>
            <option value="">Todos</option>
            {Object.entries(billStatus).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
          </select>
        </label>
      </div>
      {!data || error ? <Loading error={error} retry={reload} /> : data.items.length === 0 ? <p className="empty">No hay recibos con estos filtros.</p> : (
        <div className="table-wrap">
          <table className="cards">
            <thead><tr><th>Concepto</th>{staff && <th>Titular</th>}<th>Vence</th><th>Situación</th><th className="num">Total hoy</th></tr></thead>
            <tbody>
              {data.items.map((b) => (
                <tr key={b.id}>
                  <td><Link to={`/recibos/${b.id}`}>{b.concept}</Link><small>{b.billNumber}</small></td>
                  {staff && <td data-label="Titular">{b.citizen}</td>}
                  <td data-label="Vence">{date(b.dueDate)}</td>
                  <td data-label="Situación">{b.quote ? <span className={`tag phase-${b.quote.phase}`}>{phases[b.quote.phase]}{b.quote.rate > 0 && ` · ${b.quote.rate * 100} %`}</span> : <BillTag status={b.status} />}</td>
                  <td className="num strong" data-label="Total hoy">{money(b.quote?.total ?? b.amount)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {data && <Pager page={page} total={data.total} size={data.pageSize} onChange={setPage} />}
    </>
  )
}
