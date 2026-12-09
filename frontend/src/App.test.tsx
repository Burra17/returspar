import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import App from './App'

// Startar appen på en viss adress, med en ny cache för varje test.
function renderApp(path: string) {
  const queryClient = new QueryClient({ defaultOptions: { mutations: { retry: false } } })
  render(
    <QueryClientProvider client={queryClient}>
      <MemoryRouter initialEntries={[path]}>
        <App />
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

// Låtsas vara API:t: login svarar med en token, /me med användarens roll.
function fakeApi(login: { status: number; body: unknown }, role = 'Kund') {
  const fetchMock = vi.fn(async (url: string) => {
    if (url.endsWith('/api/auth/login')) {
      return new Response(JSON.stringify(login.body), { status: login.status })
    }
    if (url.endsWith('/api/auth/me')) {
      return new Response(JSON.stringify({ id: '1', email: 'x@example', role, customerId: null }), { status: 200 })
    }
    return new Response(null, { status: 404 })
  })
  vi.stubGlobal('fetch', fetchMock)
  return fetchMock
}

async function logIn() {
  const user = userEvent.setup()
  await user.type(screen.getByLabelText('E-post'), 'kund@nordverk.example')
  await user.type(screen.getByLabelText('Lösenord'), 'ett-langt-losenord')
  await user.click(screen.getByRole('button', { name: 'Logga in' }))
}

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('US-4.1 Logga in', () => {
  it('visar appens namn på inloggningen', () => {
    renderApp('/login')

    expect(screen.getByRole('heading', { name: 'Returspår' })).toBeInTheDocument()
  })

  it.each([
    ['Kund', 'Mina ordrar'],
    ['Tekniker', 'Arbetskö'],
    ['Centrumchef', 'Översikt'],
  ])('%s hamnar på sin startvy efter inloggning', async (role, startView) => {
    fakeApi({ status: 200, body: { accessToken: 'token', expiresAt: '2099-01-01T00:00:00Z' } }, role)
    renderApp('/login')

    await logIn()

    expect(await screen.findByRole('heading', { name: startView })).toBeInTheDocument()
  })

  it('fel uppgifter visar Fel e-post eller lösenord', async () => {
    fakeApi({ status: 401, body: { status: 401, detail: 'Fel e-post eller lösenord' } })
    renderApp('/login')

    await logIn()

    expect(await screen.findByRole('alert')).toHaveTextContent('Fel e-post eller lösenord')
  })

  it('oinloggad som öppnar orderlistan skickas till inloggningen', () => {
    renderApp('/ordrar')

    expect(screen.getByRole('button', { name: 'Logga in' })).toBeInTheDocument()
  })
})
