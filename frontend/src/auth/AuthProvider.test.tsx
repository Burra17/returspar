import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { act, render } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { AuthProvider } from './AuthProvider'
import { useAuth, type AuthContextValue } from './auth'

const REFRESH_KEY = 'returspar.refreshToken'

// Ger testet direkt tillgång till AuthProvider, utan att gå via sidorna.
function renderAuth(queryClient = new QueryClient()) {
  const auth: { current: AuthContextValue | null } = { current: null }
  function Probe() {
    auth.current = useAuth()
    return null
  }
  render(
    <QueryClientProvider client={queryClient}>
      <AuthProvider>
        <Probe />
      </AuthProvider>
    </QueryClientProvider>,
  )
  return () => auth.current!
}

const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })
const tokens = (access: string, refresh: string) =>
  json({ accessToken: access, expiresAt: '2099-01-01T00:00:00Z', refreshToken: refresh })
const me = json.bind(null, { id: '1', email: 'x@example', role: 'Kund', customerId: null })

// Ett låtsas-API där bara access token "ny-access" godkänns av /me och /api/ordrar.
function fakeApi(options: { me?: () => Response; refresh?: () => Promise<Response> } = {}) {
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    const auth = (init?.headers as Record<string, string> | undefined)?.Authorization
    if (url.endsWith('/api/auth/login')) return tokens('gammal-access', 'r1')
    if (url.endsWith('/api/auth/refresh'))
      return options.refresh ? options.refresh() : tokens('ny-access', 'r2')
    if (url.endsWith('/api/auth/logout')) return new Response(null, { status: 204 })
    if (url.endsWith('/api/auth/me')) return options.me?.() ?? me()
    return auth === 'Bearer ny-access' ? json([]) : json({}, 401)
  })
  vi.stubGlobal('fetch', fetchMock)
  return {
    callsTo: (path: string) => fetchMock.mock.calls.filter(([url]) => url.endsWith(path)).length,
  }
}

afterEach(() => {
  vi.unstubAllGlobals()
  sessionStorage.clear()
})

describe('US-4.2 Forbli inloggad, AuthProvider', () => {
  it('tva samtidiga 401 delar pa en enda fornyelse', async () => {
    const api = fakeApi()
    const auth = renderAuth()
    await auth().logIn('kund@nordverk.example', 'ett-langt-losenord')

    await Promise.all([auth().authFetch('/api/ordrar'), auth().authFetch('/api/ordrar')])

    expect(api.callsTo('/api/auth/refresh')).toBe(1)
  })

  it('401 utan sparad token gor inte att senare fornyelser slutar fungera', async () => {
    const api = fakeApi()
    const auth = renderAuth()
    await expect(auth().authFetch('/api/ordrar')).rejects.toThrow()

    await auth().logIn('kund@nordverk.example', 'ett-langt-losenord')
    const orders = await auth().authFetch('/api/ordrar')

    expect(orders).toEqual([])
    expect(api.callsTo('/api/auth/refresh')).toBe(1)
  })

  it('misslyckad inloggning lamnar ingen refresh token kvar', async () => {
    fakeApi({ me: () => json({}, 500) })
    const auth = renderAuth()

    await expect(auth().logIn('kund@nordverk.example', 'ett-langt-losenord')).rejects.toThrow()

    expect(sessionStorage.getItem(REFRESH_KEY)).toBeNull()
  })
})

describe('US-4.3 Logga ut, AuthProvider', () => {
  it('fornyelse som blir klar efter utloggning sparar ingen token', async () => {
    // Förnyelsen hålls kvar tills testet släpper den, efter att användaren loggat ut.
    let finishRefresh!: (response: Response) => void
    fakeApi({ refresh: () => new Promise((resolve) => (finishRefresh = resolve)) })
    const auth = renderAuth()
    await act(() => auth().logIn('kund@nordverk.example', 'ett-langt-losenord'))
    const pending = auth()
      .authFetch('/api/ordrar')
      .catch(() => {})
    await vi.waitFor(() => expect(finishRefresh).toBeDefined())

    act(() => auth().logOut())
    finishRefresh(tokens('ny-access', 'r2'))
    await act(() => pending)

    expect(sessionStorage.getItem(REFRESH_KEY)).toBeNull()
    expect(auth().session).toBeNull()
  })

  it('utloggning tommer cachen med forra anvandarens data', async () => {
    fakeApi()
    const queryClient = new QueryClient()
    queryClient.setQueryData(['ordrar'], [{ id: 1 }])
    const auth = renderAuth(queryClient)

    act(() => auth().logOut())

    expect(queryClient.getQueryData(['ordrar'])).toBeUndefined()
  })
})
