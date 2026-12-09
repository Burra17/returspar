import { useMutation } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { Navigate, useNavigate } from 'react-router'
import { ApiError } from '../api/client'
import { startPathFor, useAuth } from './auth'

// Vy 1 Inloggning (docs/05-design).
export function LoginPage() {
  const { session, logIn } = useAuth()
  const navigate = useNavigate()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')

  const login = useMutation({
    mutationFn: () => logIn(email, password),
    onSuccess: (user) => navigate(startPathFor(user.role), { replace: true }),
  })

  if (session) return <Navigate to={startPathFor(session.user.role)} replace />

  function handleSubmit(event: FormEvent) {
    event.preventDefault()
    login.mutate()
  }

  return (
    <main className="login">
      <h1>Returspår</h1>
      <p>Följ dina returlager från mottagning till beslut.</p>

      <form onSubmit={handleSubmit}>
        <label htmlFor="email">E-post</label>
        <input
          id="email"
          type="email"
          autoComplete="username"
          required
          value={email}
          onChange={(e) => setEmail(e.target.value)}
        />

        <label htmlFor="password">Lösenord</label>
        <input
          id="password"
          type="password"
          autoComplete="current-password"
          required
          value={password}
          onChange={(e) => setPassword(e.target.value)}
        />

        {login.isError && <p role="alert">{errorMessage(login.error)}</p>}

        <button type="submit" disabled={login.isPending}>
          {login.isPending ? 'Loggar in…' : 'Logga in'}
        </button>
      </form>
    </main>
  )
}

function errorMessage(error: Error) {
  if (error instanceof ApiError) {
    // Ett 4xx-fel med förklaring från API:t, till exempel "Fel e-post eller lösenord". Texten bestäms på
    // ett ställe, i API:t. Fel från servern själv (5xx) visar aldrig serverns egen text.
    if (error.status < 500 && error.detail) return error.detail
    return 'Något gick fel. Försök igen.'
  }
  // fetch kastar när servern inte svarar alls. API:t på Render sover efter 15 minuter utan trafik.
  return 'Kunde inte nå servern. Försök igen om en stund.'
}
