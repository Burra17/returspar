import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, within } from '@testing-library/react'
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

describe('US-1.1 Skicka in returorder', () => {
  const bearingTypes = () =>
    json([
      { id: 1, name: '6205 Spårkullager' },
      { id: 5, name: '22220 Sfäriskt rullager' },
    ])

  // Inloggad kund som står på Mina ordrar.
  async function openNewOrder(handlers: Record<string, Handler> = {}) {
    const api = fakeApi({
      '/api/auth/login': () => tokens('a', 'r'),
      '/api/auth/me': () => user(),
      '/api/bearing-types': bearingTypes,
      ...handlers,
    })
    renderApp('/login')
    await logIn()
    await userEvent.setup().click(await screen.findByRole('link', { name: 'Ny returorder' }))
    expect(await screen.findByRole('heading', { name: 'Ny returorder' })).toBeInTheDocument()
    return api
  }

  const row = (n: number) => screen.getByRole('group', { name: `Lager ${n}` })

  async function fillRow(n: number, type: string, size: string, serial: string) {
    const u = userEvent.setup()
    await u.selectOptions(within(row(n)).getByLabelText('Lagertyp'), type)
    await u.type(within(row(n)).getByLabelText('Storlek'), size)
    await u.type(within(row(n)).getByLabelText('Serienummer'), serial)
  }

  it('rader for lager gar att lagga till och ta bort', async () => {
    await openNewOrder()
    const u = userEvent.setup()

    expect(screen.getAllByRole('group')).toHaveLength(1)
    await u.click(screen.getByRole('button', { name: 'Lägg till lager' }))
    await u.click(screen.getByRole('button', { name: 'Lägg till lager' }))
    expect(screen.getAllByRole('group')).toHaveLength(3)

    await u.type(within(row(3)).getByLabelText('Serienummer'), 'SN-3')
    await u.click(within(row(2)).getByRole('button', { name: 'Ta bort' }))

    expect(screen.getAllByRole('group')).toHaveLength(2)
    // Raden som var nummer 3 är nu nummer 2 och har kvar det som skrevs i den.
    expect(within(row(2)).getByLabelText('Serienummer')).toHaveValue('SN-3')
  })

  it('skickad order visar ordernumret pa Mina ordrar', async () => {
    const api = await openNewOrder({ '/api/orders': () => json({ id: 7, orderNumber: 'RO-1001' }, 201) })
    const u = userEvent.setup()

    await u.type(screen.getByLabelText('Kontaktperson'), 'Anna Andersson')
    await u.type(screen.getByLabelText('Er referens (frivillig)'), 'IO-55')
    await fillRow(1, '6205 Spårkullager', '25x52x15 mm', 'SN-1')
    await u.click(screen.getByRole('button', { name: 'Lägg till lager' }))
    await fillRow(2, '22220 Sfäriskt rullager', '100x180x46 mm', 'SN-2')
    await u.click(screen.getByRole('button', { name: 'Skicka order' }))

    expect(await screen.findByRole('heading', { name: 'Mina ordrar' })).toBeInTheDocument()
    expect(screen.getByRole('status')).toHaveTextContent('Ordern RO-1001 är skickad')
    expect(api.bodySentTo('/api/orders')).toEqual({
      contactPerson: 'Anna Andersson',
      customerReference: 'IO-55',
      bearings: [
        { bearingTypeId: 1, size: '25x52x15 mm', serialNumber: 'SN-1' },
        { bearingTypeId: 5, size: '100x180x46 mm', serialNumber: 'SN-2' },
      ],
    })
  })

  it('serverns fel visas vid ratt falt och ratt rad', async () => {
    await openNewOrder({
      '/api/orders': () =>
        json(
          {
            status: 400,
            errors: {
              contactPerson: ['Ange kontaktperson.'],
              'bearings[1].serialNumber': ['Serienumret finns redan i ordern.'],
            },
          },
          400,
        ),
    })
    const u = userEvent.setup()
    await fillRow(1, '6205 Spårkullager', '25x52x15 mm', 'SN-1')
    await u.click(screen.getByRole('button', { name: 'Lägg till lager' }))
    await fillRow(2, '6205 Spårkullager', '25x52x15 mm', 'SN-1')

    await u.click(screen.getByRole('button', { name: 'Skicka order' }))

    const contact = await screen.findByLabelText('Kontaktperson')
    await screen.findByText('Ange kontaktperson.')
    expect(contact).toHaveAccessibleDescription('Ange kontaktperson.')
    expect(contact).toHaveAttribute('aria-invalid', 'true')
    const serial2 = within(row(2)).getByLabelText('Serienummer')
    expect(serial2).toHaveAccessibleDescription('Serienumret finns redan i ordern.')
    expect(within(row(1)).getByLabelText('Serienummer')).not.toHaveAttribute('aria-invalid', 'true')
    // Kunden står kvar på formuläret med det som skrevs.
    expect(screen.getByRole('heading', { name: 'Ny returorder' })).toBeInTheDocument()
    expect(serial2).toHaveValue('SN-1')
  })

  it('order utan lager visar Lagg till minst ett lager', async () => {
    await openNewOrder({
      '/api/orders': () => json({ status: 400, errors: { bearings: ['Lägg till minst ett lager.'] } }, 400),
    })
    const u = userEvent.setup()

    await u.type(screen.getByLabelText('Kontaktperson'), 'Anna Andersson')
    await u.click(within(row(1)).getByRole('button', { name: 'Ta bort' }))
    await u.click(screen.getByRole('button', { name: 'Skicka order' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Lägg till minst ett lager.')
  })

  it('felet foljer med raden nar en rad ovanfor tas bort', async () => {
    await openNewOrder({
      '/api/orders': () =>
        json(
          { status: 400, errors: { 'bearings[1].serialNumber': ['Serienumret finns redan i ordern.'] } },
          400,
        ),
    })
    const u = userEvent.setup()
    await fillRow(1, '6205 Spårkullager', '25x52x15 mm', 'SN-1')
    await u.click(screen.getByRole('button', { name: 'Lägg till lager' }))
    await fillRow(2, '6205 Spårkullager', '25x52x15 mm', 'SN-1')
    await u.click(screen.getByRole('button', { name: 'Skicka order' }))
    await screen.findByText('Serienumret finns redan i ordern.')

    await u.click(within(row(1)).getByRole('button', { name: 'Ta bort' }))

    // Raden med felet är nu rad 1, och felet ska stå kvar på den och inte hamna på någon annan.
    const serial = within(row(1)).getByLabelText('Serienummer')
    expect(serial).toHaveValue('SN-1')
    expect(serial).toHaveAccessibleDescription('Serienumret finns redan i ordern.')
    expect(screen.getAllByText('Serienumret finns redan i ordern.')).toHaveLength(1)
  })

  it('utgangen session nar ordern skickas leder till inloggningen', async () => {
    // UC-1 4d: servern nekar både anropet och förnyelsen.
    await openNewOrder({
      '/api/orders': () => json({ status: 401 }, 401),
      '/api/auth/refresh': () => json({ status: 401, detail: 'Logga in igen' }, 401),
    })
    const u = userEvent.setup()

    await u.type(screen.getByLabelText('Kontaktperson'), 'Anna Andersson')
    await u.click(screen.getByRole('button', { name: 'Skicka order' }))

    expect(await screen.findByRole('button', { name: 'Logga in' })).toBeInTheDocument()
  })

  it('avbryt gar tillbaka till Mina ordrar utan att skicka nagot', async () => {
    const api = await openNewOrder()

    await userEvent.setup().click(screen.getByRole('link', { name: 'Avbryt' }))

    expect(await screen.findByRole('heading', { name: 'Mina ordrar' })).toBeInTheDocument()
    expect(api.callsTo('/api/orders')).toBe(0)
  })
})
