import { useState } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api'
import { categories, claimStatus, date } from '../text'
import type { ClaimStatus, Me } from '../types'
import { ClaimTag, Loading, Pager, useLoad } from '../ui'

export function Claims({ me }: { me: Me }) {
  const staff = me.role !== 'Citizen'
  const [status, setStatus] = useState<ClaimStatus | ''>(me.role === 'Supervisor' ? 'PendingSupervisor' : '')
  const [mine, setMine] = useState(false)
  const [page, setPage] = useState(1)
  const { data, error, reload } = useLoad(() => api.claims({ status: status || undefined, mine: mine || undefined, page }), [status, mine, page])

  return (
    <>
      <h1>{staff ? 'Reclamaciones' : 'Mis reclamaciones'}</h1>
      <div className="filters">
        <label>Estado
          <select value={status} onChange={(e) => { setStatus(e.target.value as ClaimStatus | ''); setPage(1) }}>
            <option value="">Todos</option>
            {Object.entries(claimStatus).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
          </select>
        </label>
        {staff && <label className="check"><input type="checkbox" checked={mine} onChange={(e) => { setMine(e.target.checked); setPage(1) }} />Solo las mías</label>}
      </div>
      {!data || error ? <Loading error={error} retry={reload} /> : data.items.length === 0 ? (
        <p className="empty">{staff ? 'No hay reclamaciones con estos filtros.' : 'No tienes reclamaciones. Puedes crear una desde un recibo.'}</p>
      ) : (
        <div className="table-wrap">
          <table className="cards">
            <thead><tr><th>Asunto</th>{staff && <th>Ciudadano</th>}<th>Categoría</th>{staff && <th>Asignada a</th>}<th>Fecha</th><th>Estado</th></tr></thead>
            <tbody>
              {data.items.map((c) => (
                <tr key={c.id}>
                  <td><Link to={`/reclamaciones/${c.id}`}>{c.subject}</Link><small>{c.number}</small></td>
                  {staff && <td data-label="Ciudadano">{c.citizen}</td>}
                  <td data-label="Categoría">{c.category ? categories[c.category] : 'Sin clasificar'}</td>
                  {staff && <td data-label="Asignada a">{c.assignedTo ?? 'Nadie'}</td>}
                  <td data-label="Fecha">{date(c.createdAt)}</td>
                  <td data-label="Estado"><ClaimTag status={c.status} /></td>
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
