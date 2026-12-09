import { useState, type ReactNode } from 'react'
import { apiFetch } from '../api/client'
import { AuthContext, type CurrentUser, type Session } from './auth'

type LoginResponse = { accessToken: string; expiresAt: string }

// Access token ligger bara i minnet (docs/06). Ett skript som injiceras på sidan kan inte läsa den ur
// localStorage, och den försvinner när fliken stängs. Förnyelse kommer med US-4.2.
export function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<Session | null>(null)

  async function logIn(email: string, password: string) {
    const { accessToken } = await apiFetch<LoginResponse>('/api/auth/login', {
      method: 'POST',
      body: { email, password },
    })
    const user = await apiFetch<CurrentUser>('/api/auth/me', { token: accessToken })
    setSession({ user, accessToken })
    return user
  }

  return <AuthContext value={{ session, logIn }}>{children}</AuthContext>
}
