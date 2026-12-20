import { useEffect, useState } from 'react'
import { Navigate, NavLink, Route, Routes, useNavigate } from 'react-router-dom'
import { api, ApiError } from './api'
import { roles } from './text'
import type { Me } from './types'
import { Loading } from './ui'
import { Login } from './pages/Login'
import { Bills } from './pages/Bills'
import { BillDetail } from './pages/BillDetail'
import { Claims } from './pages/Claims'
import { ClaimDetail } from './pages/ClaimDetail'
import { Dashboard } from './pages/Dashboard'

export function App() {
  const [me, setMe] = useState<Me | null>()
  const [error, setError] = useState('')
  const navigate = useNavigate()

  const loadMe = () => {
    setError('')
    api.me().then(setMe, (e: ApiError) => (e.status === 401 ? setMe(null) : setError(e.message)))
  }
  useEffect(() => {
    loadMe()
    const expired = () => setMe(null)
    window.addEventListener('session-expired', expired)
    return () => window.removeEventListener('session-expired', expired)
  }, [])

  const enter = (user: Me) => { setMe(user); navigate('/') }
  const leave = async () => { await api.logout().catch(() => {}); setMe(null); navigate('/') }

  if (me === undefined) return <main className="page"><Loading error={error} retry={loadMe} /></main>
  if (me === null) return <Login onEnter={enter} />

  const home = me.role === 'Citizen' ? '/recibos' : me.role === 'Agent' ? '/reclamaciones' : '/panel'
  return (
    <>
      <header className="top">
        <div className="top-in">
          <NavLink to={home} className="brand"><img src="/icon.svg" alt="" width="24" height="24" />TributaFlow</NavLink>
          <nav aria-label="Principal">
            {me.role === 'Supervisor' && <NavLink to="/panel">Panel</NavLink>}
            <NavLink to="/recibos">Recibos</NavLink>
            <NavLink to="/reclamaciones">Reclamaciones</NavLink>
          </nav>
          <div className="who"><span>{me.fullName}<small>{roles[me.role]}</small></span><button className="link" onClick={leave}>Salir</button></div>
        </div>
      </header>
      <main className="page">
        <Routes>
          <Route path="/recibos" element={<Bills me={me} />} />
          <Route path="/recibos/:id" element={<BillDetail me={me} />} />
          <Route path="/reclamaciones" element={<Claims me={me} />} />
          <Route path="/reclamaciones/:id" element={<ClaimDetail me={me} />} />
          {me.role === 'Supervisor' && <Route path="/panel" element={<Dashboard />} />}
          <Route path="*" element={<Navigate to={home} replace />} />
        </Routes>
      </main>
    </>
  )
}
