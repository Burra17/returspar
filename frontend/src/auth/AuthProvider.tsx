import { useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState, type ReactNode } from 'react'
import { ApiError, apiFetch } from '../api/client'
import { AuthContext, type CurrentUser, type Session } from './auth'
import { refreshTokenStore } from './refreshTokenStore'

type TokenResponse = { accessToken: string; expiresAt: string; refreshToken: string }

const isUnauthorized = (error: unknown) => error instanceof ApiError && error.status === 401

// Håller inloggningen. Access token (15 minuter) ligger bara i minnet, refresh token i sessionStorage.
export function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<Session | null>(null)
  const [restoring, setRestoring] = useState(() => refreshTokenStore.get() !== null)
  const accessToken = useRef<string | null>(null)
  const refreshing = useRef<Promise<string | null> | null>(null)
  // Ökar vid varje utloggning. Ett svar som startade före utloggningen känns igen på att räknaren har
  // ändrats, och får inte spara något: annars kan en förnyelse logga in användaren igen.
  const logoutCount = useRef(0)
  const queryClient = useQueryClient()

  function saveTokens(tokens: TokenResponse) {
    accessToken.current = tokens.accessToken
    refreshTokenStore.set(tokens.refreshToken)
  }

  function logOutLocally() {
    logoutCount.current++
    refreshing.current = null
    accessToken.current = null
    refreshTokenStore.clear()
    // Nästa användare på en delad surfplatta ska inte se den förras data, inte ens kort.
    queryClient.clear()
    setSession(null)
  }

  // Byter refresh token mot ett nytt par. Alla som behöver en ny token samtidigt väntar på SAMMA
  // förnyelse: två förnyelser med samma token räknas av API:t som återanvändning, och då återkallas
  // hela kedjan och användaren loggas ut. Null betyder att inloggningen inte går att förnya.
  function refreshAccessToken() {
    const stored = refreshTokenStore.get()
    if (!stored) return Promise.resolve(null)

    // Ref:en nollställs först när löftet är klart. (Ett finally inuti funktionen kunde köras innan
    // löftet ens sparats i ref:en, och då blev ett gammalt löfte kvar för alltid.)
    refreshing.current ??= renewWith(stored).finally(() => {
      refreshing.current = null
    })
    return refreshing.current
  }

  async function renewWith(refreshToken: string) {
    const startedAt = logoutCount.current
    try {
      const tokens = await apiFetch<TokenResponse>('/api/auth/refresh', {
        method: 'POST',
        body: { refreshToken },
      })
      if (logoutCount.current !== startedAt) return null
      saveTokens(tokens)
      return accessToken.current
    } catch (error) {
      // 401: kedjan är slut, återkallad eller okänd. Andra fel (nätverket) behåller token till nästa försök.
      if (isUnauthorized(error)) {
        logOutLocally()
        return null
      }
      throw error
    }
  }

  async function authFetch<T>(path: string, options: { method?: string; body?: unknown } = {}) {
    try {
      return await apiFetch<T>(path, { ...options, token: accessToken.current ?? undefined })
    } catch (error) {
      if (!isUnauthorized(error)) throw error
      const fresh = await refreshAccessToken()
      if (!fresh) throw error
      return apiFetch<T>(path, { ...options, token: fresh })
    }
  }

  async function logIn(email: string, password: string) {
    saveTokens(
      await apiFetch<TokenResponse>('/api/auth/login', { method: 'POST', body: { email, password } }),
    )
    try {
      const user = await authFetch<CurrentUser>('/api/auth/me')
      setSession({ user })
      return user
    } catch (error) {
      // Inloggningen blev inte klar. Ingen token får ligga kvar och logga in tyst vid nästa omladdning.
      logOutLocally()
      throw error
    }
  }

  function logOut() {
    const stored = refreshTokenStore.get()
    // Webbläsaren rensas först. En delad surfplatta ska vara utloggad även om API:t inte svarar.
    logOutLocally()
    if (stored) {
      apiFetch('/api/auth/logout', { method: 'POST', body: { refreshToken: stored } }).catch(() => {
        // Token finns inte längre kvar i webbläsaren. Kedjan går ut av sig själv efter högst 7 dagar.
      })
    }
  }

  // Efter en omladdning: förnya den sparade inloggningen i stället för att visa inloggningssidan.
  useEffect(() => {
    if (!restoring) return
    const startedAt = logoutCount.current
    refreshAccessToken()
      .then((token) => (token ? authFetch<CurrentUser>('/api/auth/me') : null))
      .then((user) => {
        if (logoutCount.current === startedAt) setSession(user ? { user } : null)
      })
      .catch(() => setSession(null))
      .finally(() => setRestoring(false))
    // Körs bara när appen startar. Funktionerna ovan läser refs, inte state, så de blir aldrig inaktuella.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  return <AuthContext value={{ session, restoring, logIn, logOut, authFetch }}>{children}</AuthContext>
}
