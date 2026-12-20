import { useState, type FormEvent } from 'react'
import { api } from '../api'
import type { Me } from '../types'
import { ErrorText, useAction } from '../ui'

const demo = [['lucia', 'Lucía, ciudadana'], ['nora', 'Nora, agente'], ['tomas', 'Tomás, supervisor']]

export function Login({ onEnter }: { onEnter: (me: Me) => void }) {
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const { busy, error, run } = useAction()
  const submit = (e: FormEvent) => { e.preventDefault(); void run(async () => onEnter(await api.login(email, password))) }

  return (
    <main className="login">
      <section className="login-intro">
        <p className="brand"><img src="/icon.svg" alt="" width="28" height="28" />TributaFlow</p>
        <h1>Tus recibos municipales, claros.</h1>
        <p>Consulta lo que debes, paga a tiempo y reclama si algo está mal.</p>
        <p className="muted">Proyecto de demostración. Vallmar, sus vecinos y sus pagos son inventados.</p>
      </section>
      <form className="slip login-form" onSubmit={submit}>
        <h2>Entrar</h2>
        <label>Correo<input type="email" autoComplete="username" required value={email} onChange={(e) => setEmail(e.target.value)} /></label>
        <label>Contraseña<input type="password" autoComplete="current-password" required value={password} onChange={(e) => setPassword(e.target.value)} /></label>
        <ErrorText>{error}</ErrorText>
        <button className="button primary" disabled={busy}>{busy ? 'Entrando…' : 'Entrar'}</button>
        <fieldset>
          <legend>Rellenar con un usuario de prueba</legend>
          {demo.map(([name, label]) => (
            <button type="button" className="link" key={name} onClick={() => { setEmail(`${name}@vallmar.test`); setPassword('Demo1234!') }}>{label}</button>
          ))}
        </fieldset>
      </form>
    </main>
  )
}
