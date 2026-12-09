import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { StrictMode } from 'react'
import { MemoryRouter } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import App from './App'

const REFRESH_KEY = 'returspar.refreshToken'

// Startar appen på en viss adress, med en ny cache för varje test. StrictMode som i main.tsx:
// React kör då effekter två gånger, precis som i utveckling.
function renderApp(path: string) {
  const queryClient = new QueryClient({ defaultOptions: { mutations: { retry: false } } })
  render(
    <StrictMode>
      <QueryClientProvider client={queryClient}>
        <MemoryRouter initialEntries={[path]}>
          <App />
        </MemoryRouter>
      </QueryClientProvider>
    </StrictMode>,
  )
}

type Handler = (init: RequestInit | undefined) => Response
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })
const tokens = (access: string, refresh: string) =>
  json({ accessToken: access, expiresAt: '2099-01-01T00:00:00Z', refreshToken: refresh })
const user = (role = 'Kund') => json({ id: '1', email: 'x@example', role, customerId: null })
const bearer = (init: RequestInit | undefined) =>
  (init?.headers as Record<string, string> | undefined)?.Authorization

// Låtsas vara API:t. Varje adress får ett svar, och alla anrop räknas.
function fakeApi(handlers: Record<string, Handler>) {
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    const path = Object.keys(handlers).find((p) => url.endsWith(p))
    return path ? handlers[path](init) : new Response(null, { status: 404 })
  })
  vi.stubGlobal('fetch', fetchMock)
  const callsTo = (path: string) => fetchMock.mock.calls.filter(([url]) => url.endsWith(path))
  return {
    callsTo: (path: string) => callsTo(path).length,
    // Det som skickades i body vid första anropet till adressen.
    bodySentTo: (path: string) => JSON.parse(String(callsTo(path)[0]?.[1]?.body)),
  }
}

async function logIn() {
  const u = userEvent.setup()
  await u.type(screen.getByLabelText('E-post'), 'kund@nordverk.example')
  await u.type(screen.getByLabelText('Lösenord'), 'ett-langt-losenord')
  await u.click(screen.getByRole('button', { name: 'Logga in' }))
}

afterEach(() => {
  vi.unstubAllGlobals()
  sessionStorage.clear()
})

describe('US-4.1 Logga in', () => {
  it('visar appens namn pa inloggningen', () => {
    renderApp('/login')

    expect(screen.getByRole('heading', { name: 'Returspår' })).toBeInTheDocument()
  })

  it.each([
    ['Kund', 'Mina ordrar'],
    ['Tekniker', 'Arbetskö'],
    ['Centrumchef', 'Översikt'],
  ])('%s hamnar pa sin startvy efter inloggning', async (role, startView) => {
    fakeApi({ '/api/auth/login': () => tokens('a', 'r'), '/api/auth/me': () => user(role) })
    renderApp('/login')

    await logIn()

    expect(await screen.findByRole('heading', { name: startView })).toBeInTheDocument()
  })

  it('fel uppgifter visar Fel e-post eller losenord', async () => {
    fakeApi({ '/api/auth/login': () => json({ status: 401, detail: 'Fel e-post eller lösenord' }, 401) })
    renderApp('/login')

    await logIn()

    expect(await screen.findByRole('alert')).toHaveTextContent('Fel e-post eller lösenord')
  })

  it('for manga forsok visar att man ska vanta (MB-6)', async () => {
    fakeApi({
      '/api/auth/login': () =>
        json({ status: 429, detail: 'För många försök. Vänta en minut och försök igen.' }, 429),
    })
    renderApp('/login')

    await logIn()

    expect(await screen.findByRole('alert')).toHaveTextContent('För många försök')
  })

  it('fel fran servern efter godkand inloggning visar inte fel losenord', async () => {
    fakeApi({ '/api/auth/login': () => tokens('a', 'r'), '/api/auth/me': () => json({}, 500) })
    renderApp('/login')

    await logIn()

    const alert = await screen.findByRole('alert')
    expect(alert).not.toHaveTextContent('Fel e-post eller lösenord')
    expect(alert).toHaveTextContent('Något gick fel')
  })

  it('oinloggad som oppnar orderlistan skickas till inloggningen', () => {
    renderApp('/ordrar')

    expect(screen.getByRole('button', { name: 'Logga in' })).toBeInTheDocument()
  })
})

describe('US-4.2 Forbli inloggad', () => {
  it('en omladdning med sparad refresh token behaller inloggningen och fornyar bara en gang', async () => {
    sessionStorage.setItem(REFRESH_KEY, 'sparad')
    const api = fakeApi({
      '/api/auth/refresh': () => tokens('ny-access', 'ny-refresh'),
      '/api/auth/me': (init) => (bearer(init) === 'Bearer ny-access' ? user() : json({}, 401)),
    })

    renderApp('/ordrar')

    expect(await screen.findByRole('heading', { name: 'Mina ordrar' })).toBeInTheDocument()
    expect(sessionStorage.getItem(REFRESH_KEY)).toBe('ny-refresh')
    // Två förnyelser med samma token skulle räknas som återanvändning och logga ut användaren.
    expect(api.callsTo('/api/auth/refresh')).toBe(1)
  })

  it('utgangen access token fornyas och anropet gors om', async () => {
    const api = fakeApi({
      '/api/auth/login': () => tokens('gammal-access', 'r1'),
      '/api/auth/refresh': () => tokens('ny-access', 'r2'),
      '/api/auth/me': (init) => (bearer(init) === 'Bearer ny-access' ? user() : json({}, 401)),
    })
    renderApp('/login')

    await logIn()

    expect(await screen.findByRole('heading', { name: 'Mina ordrar' })).toBeInTheDocument()
    expect(api.callsTo('/api/auth/refresh')).toBe(1)
  })

  it('nekad fornyelse skickar till inloggningen och tar bort sparad token', async () => {
    sessionStorage.setItem(REFRESH_KEY, 'aterkallad')
    fakeApi({ '/api/auth/refresh': () => json({ status: 401, detail: 'Logga in igen' }, 401) })

    renderApp('/ordrar')

    expect(await screen.findByRole('button', { name: 'Logga in' })).toBeInTheDocument()
    expect(sessionStorage.getItem(REFRESH_KEY)).toBeNull()
  })
})

describe('US-4.3 Logga ut', () => {
  it('inloggad ser sin e-post och en knapp for att logga ut', async () => {
    fakeApi({ '/api/auth/login': () => tokens('a', 'r'), '/api/auth/me': () => user() })
    renderApp('/login')

    await logIn()

    expect(await screen.findByRole('button', { name: 'Logga ut' })).toBeInTheDocument()
    expect(screen.getByText('x@example')).toBeInTheDocument()
    expect(screen.getByText('Kund')).toBeInTheDocument()
  })

  it('utloggning skickar till inloggningen och aterkallar token pa servern', async () => {
    const api = fakeApi({
      '/api/auth/login': () => tokens('a', 'min-refresh'),
      '/api/auth/me': () => user(),
      '/api/auth/logout': () => new Response(null, { status: 204 }),
    })
    renderApp('/login')
    await logIn()

    await userEvent.click(await screen.findByRole('button', { name: 'Logga ut' }))

    expect(await screen.findByRole('button', { name: 'Logga in' })).toBeInTheDocument()
    expect(sessionStorage.getItem(REFRESH_KEY)).toBeNull()
    expect(api.bodySentTo('/api/auth/logout')).toEqual({ refreshToken: 'min-refresh' })
  })

  it('utloggning fungerar aven nar servern inte svarar', async () => {
    fakeApi({
      '/api/auth/login': () => tokens('a', 'r'),
      '/api/auth/me': () => user(),
      '/api/auth/logout': () => {
        throw new TypeError('Failed to fetch')
      },
    })
    renderApp('/login')
    await logIn()

    await userEvent.click(await screen.findByRole('button', { name: 'Logga ut' }))

    // En delad surfplatta ska aldrig stå kvar inloggad för att API:t sover.
    expect(await screen.findByRole('button', { name: 'Logga in' })).toBeInTheDocument()
    expect(sessionStorage.getItem(REFRESH_KEY)).toBeNull()
  })
})
