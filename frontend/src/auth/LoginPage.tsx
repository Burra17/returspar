import { useMutation } from '@tanstack/react-query'
import { useEffect, useState, type FormEvent } from 'react'
import { Navigate, useNavigate } from 'react-router'
import { ApiError, wakeApi } from '../api/client'
import { startPathFor, useAuth } from './auth'

// Så länge tar en vanlig inloggning aldrig. Efter det förklaras väntan (#87).
const slowAfterMs = 3000

// Vy 1 Inloggning (docs/05-design).
export function LoginPage() {
  const { session, logIn } = useAuth()
  const navigate = useNavigate()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [slow, setSlow] = useState(false)

  const login = useMutation({
    mutationFn: () => logIn(email, password),
    onSuccess: (user) => navigate(startPathFor(user.role), { replace: true }),
  })

  // Väck API:t medan användaren skriver, så att inloggningen oftast går fort även efter en paus.
  useEffect(() => wakeApi(), [])

  useEffect(() => {
    if (!login.isPending) return
    const timer = setTimeout(() => setSlow(true), slowAfterMs)
    return () => {
      clearTimeout(timer)
      setSlow(false)
    }
  }, [login.isPending])

  if (session) return <Navigate to={startPathFor(session.user.role)} replace />

  function handleSubmit(event: FormEvent) {
    event.preventDefault()
    login.mutate()
  }

  return (
    <main className="login">
      <h1>Returspår</h1>
      <p className="login-tagline">Följ dina returlager från mottagning till beslut.</p>

      <form className="login-card" onSubmit={handleSubmit}>
        <div className="field">
          <label htmlFor="email">E-post</label>
          <input
            id="email"
            type="email"
            autoComplete="username"
            required
            value={email}
            onChange={(e) => setEmail(e.target.value)}
          />
        </div>

        <div className="field">
          <label htmlFor="password">Lösenord</label>
          <input
            id="password"
            type="password"
            autoComplete="current-password"
            required
            value={password}
            onChange={(e) => setPassword(e.target.value)}
          />
        </div>

        {login.isError && <p role="alert">{errorMessage(login.error)}</p>}

        <button type="submit" disabled={login.isPending}>
          {login.isPending ? 'Loggar in…' : 'Logga in'}
        </button>

        {slow && (
          <p role="status" className="hint">
            Servern startar, det kan ta upp till en minut. Den somnar när ingen har använt appen på en stund.
          </p>
        )}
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
