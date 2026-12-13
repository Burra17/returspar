import { focusManager, QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { StrictMode } from 'react'
import { MemoryRouter } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import App from './App'

const REFRESH_KEY = 'returspar.refreshToken'

// Startar appen på en viss adress, med en ny cache för varje test. StrictMode som i main.tsx:
// React kör då effekter två gånger, precis som i utveckling.
function renderApp(path: string) {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  })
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

type Handler = (init: RequestInit | undefined) => Response | Promise<Response>
const json = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })
const tokens = (access: string, refresh: string) =>
  json({ accessToken: access, expiresAt: '2099-01-01T00:00:00Z', refreshToken: refresh })
const user = (role = 'Kund', customerName: string | null = null) =>
  json({ id: '1', email: 'x@example', role, customerId: null, customerName })
// Statusen i inspektionens faktaruta (#91).
const statusLine = () => screen.getByText('Status', { selector: 'dt' }).nextElementSibling
// Ett anrop som aldrig får svar, för att se vad sidan visar medan den väntar.
const never = () => new Promise<Response>(() => {})
const bearer = (init: RequestInit | undefined) =>
  (init?.headers as Record<string, string> | undefined)?.Authorization

// Om en nyckel som '/api/orders' eller 'POST /api/orders' gäller ett anrop. Utan metod gäller den alla metoder.
function matches(key: string, url: string, init: RequestInit | undefined) {
  const [method, path] = key.includes(' ') ? key.split(' ') : [undefined, key]
  return url.endsWith(path) && (method === undefined || method === (init?.method ?? 'GET'))
}

// Låtsas vara API:t. Varje adress, eller metod och adress, får ett svar, och alla anrop räknas.
function fakeApi(handlers: Record<string, Handler>) {
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    const key = Object.keys(handlers).find((k) => matches(k, url, init))
    return key ? handlers[key](init) : new Response(null, { status: 404 })
  })
  vi.stubGlobal('fetch', fetchMock)
  const callsTo = (key: string) => fetchMock.mock.calls.filter(([url, init]) => matches(key, url, init))
  return {
    callsTo: (key: string) => callsTo(key).length,
    // Det som skickades i body vid första anropet till adressen.
    bodySentTo: (key: string) => JSON.parse(String(callsTo(key)[0]?.[1]?.body)),
  }
}

async function logIn() {
  const u = userEvent.setup()
  await u.type(screen.getByLabelText('E-post'), 'kund@nordverk.example')
  await u.type(screen.getByLabelText('Lösenord'), 'ett-langt-losenord')
  await u.click(screen.getByRole('button', { name: 'Logga in' }))
}

afterEach(() => {
  vi.useRealTimers()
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

describe('#87 Designgrund', () => {
  it('inloggningssidan vacker API:t medan anvandaren skriver', async () => {
    const api = fakeApi({ '/health': () => json({ status: 'ok' }) })
    renderApp('/login')

    await waitFor(() => expect(api.callsTo('/health')).toBeGreaterThan(0))
  })

  it('langsam inloggning forklarar efter 3 sekunder att servern startar', async () => {
    fakeApi({ '/api/auth/login': never })
    renderApp('/login')
    const u = userEvent.setup()
    await u.type(screen.getByLabelText('E-post'), 'kund@nordverk.example')
    await u.type(screen.getByLabelText('Lösenord'), 'ett-langt-losenord')
    // Den falska klockan styr bara väntan efter klicket.
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
    fireEvent.click(screen.getByRole('button', { name: 'Logga in' }))
    // TanStack Query meddelar ändringar med setTimeout(0), så inloggningen syns som pågående först här.
    act(() => vi.advanceTimersByTime(0))

    act(() => vi.advanceTimersByTime(2900))
    expect(screen.queryByText(/Servern startar/)).not.toBeInTheDocument()

    act(() => vi.advanceTimersByTime(200))
    expect(screen.getByText(/Servern startar/)).toBeInTheDocument()
  })

  it('headern visar kundens foretag och leder till startvyn', async () => {
    fakeApi({
      '/api/auth/login': () => tokens('a', 'r'),
      '/api/auth/me': () => user('Kund', 'Nordverk AB'),
      '/api/orders': () => json([]),
    })
    renderApp('/login')

    await logIn()

    const header = await screen.findByRole('banner')
    expect(within(header).getByText('Nordverk AB')).toBeInTheDocument()
    expect(within(header).getByRole('link', { name: 'Returspår' })).toHaveAttribute('href', '/ordrar')
  })

  it('laddning visas som status sa att skarmlasare laser upp den', async () => {
    fakeApi({ '/api/auth/login': () => tokens('a', 'r'), '/api/auth/me': () => user(), '/api/orders': never })
    renderApp('/login')

    await logIn()

    const statuses = await screen.findAllByRole('status')
    expect(statuses.some((s) => s.textContent?.includes('Laddar ordrar'))).toBe(true)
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

  // #89: kunden vet inte vilket format storleken har eller var serienumret står.
  it('storlek och serienummer har hjalptexter med exempel', async () => {
    await openNewOrder()

    expect(within(row(1)).getByLabelText('Storlek')).toHaveAccessibleDescription(
      'Innerdiameter × ytterdiameter × bredd, till exempel 25x52x15 mm',
    )
    expect(within(row(1)).getByLabelText('Serienummer')).toHaveAccessibleDescription(
      'Står på lagret, till exempel NV-D201',
    )
  })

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
    const api = await openNewOrder({ 'POST /api/orders': () => json({ id: 7, orderNumber: 'RO-1001' }, 201) })
    const u = userEvent.setup()

    await u.type(screen.getByLabelText('Kontaktperson'), 'Anna Andersson')
    await u.type(screen.getByLabelText('Er referens (frivillig)'), 'IO-55')
    await fillRow(1, '6205 Spårkullager', '25x52x15 mm', 'SN-1')
    await u.click(screen.getByRole('button', { name: 'Lägg till lager' }))
    await fillRow(2, '22220 Sfäriskt rullager', '100x180x46 mm', 'SN-2')
    await u.click(screen.getByRole('button', { name: 'Skicka order' }))

    expect(await screen.findByRole('heading', { name: 'Mina ordrar' })).toBeInTheDocument()
    expect(screen.getByRole('status')).toHaveTextContent('Ordern RO-1001 är skickad')
    expect(api.bodySentTo('POST /api/orders')).toEqual({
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
      'POST /api/orders': () =>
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
    expect(serial2).toHaveAccessibleDescription(/^Serienumret finns redan i ordern\./)
    expect(within(row(1)).getByLabelText('Serienummer')).not.toHaveAttribute('aria-invalid', 'true')
    // Kunden står kvar på formuläret med det som skrevs.
    expect(screen.getByRole('heading', { name: 'Ny returorder' })).toBeInTheDocument()
    expect(serial2).toHaveValue('SN-1')
  })

  it('order utan lager visar Lagg till minst ett lager', async () => {
    await openNewOrder({
      'POST /api/orders': () =>
        json({ status: 400, errors: { bearings: ['Lägg till minst ett lager.'] } }, 400),
    })
    const u = userEvent.setup()

    await u.type(screen.getByLabelText('Kontaktperson'), 'Anna Andersson')
    await u.click(within(row(1)).getByRole('button', { name: 'Ta bort' }))
    await u.click(screen.getByRole('button', { name: 'Skicka order' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Lägg till minst ett lager.')
  })

  it('felet foljer med raden nar en rad ovanfor tas bort', async () => {
    await openNewOrder({
      'POST /api/orders': () =>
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
    expect(serial).toHaveAccessibleDescription(/^Serienumret finns redan i ordern\./)
    expect(screen.getAllByText('Serienumret finns redan i ordern.')).toHaveLength(1)
  })

  it('utgangen session nar ordern skickas leder till inloggningen', async () => {
    // UC-1 4d: servern nekar både anropet och förnyelsen.
    await openNewOrder({
      'POST /api/orders': () => json({ status: 401 }, 401),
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
    expect(api.callsTo('POST /api/orders')).toBe(0)
  })
})

describe('US-1.2 Se foretagets ordrar', () => {
  const order = (
    orderNumber: string,
    statusCounts: Record<string, number>,
    customerReference: string | null = null,
  ) => ({
    id: Number(orderNumber.slice(3)),
    orderNumber,
    customerReference,
    createdAt: '2026-12-10T09:00:00Z',
    bearingCount: Object.values(statusCounts).reduce((a, b) => a + b, 0),
    statusCounts,
  })

  // Inloggad kund som landar på Mina ordrar.
  async function openOrderList(orders: Handler) {
    const api = fakeApi({
      '/api/auth/login': () => tokens('a', 'r'),
      '/api/auth/me': () => user(),
      'GET /api/orders': orders,
    })
    renderApp('/login')
    await logIn()
    expect(await screen.findByRole('heading', { name: 'Mina ordrar' })).toBeInTheDocument()
    return api
  }

  it('visar ordrarna med datum, antal lager och antal per status', async () => {
    await openOrderList(() =>
      json([order('RO-1002', { Registered: 2, Received: 1 }, 'IO-55'), order('RO-1001', { Registered: 1 })]),
    )

    const rows = await screen.findAllByRole('row')
    // Rubrikraden och två ordrar, i den ordning API:t skickar dem (nyast först).
    expect(rows).toHaveLength(3)
    expect(rows[1]).toHaveTextContent('RO-1002')
    expect(rows[1]).toHaveTextContent('IO-55')
    expect(rows[1]).toHaveTextContent('2026-12-10')
    expect(within(rows[1]).getByRole('cell', { name: '3' })).toBeInTheDocument()
    expect(rows[1]).toHaveTextContent('2 Registrerad')
    expect(rows[1]).toHaveTextContent('1 Mottagen')
    expect(rows[2]).toHaveTextContent('RO-1001')
  })

  it('tom lista visar Inga ordrar an och Skapa din forsta', async () => {
    await openOrderList(() => json([]))

    expect(await screen.findByText('Inga ordrar än')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Skapa din första' })).toHaveAttribute('href', '/ordrar/ny')
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })

  it('statusarna visas i flodets ordning oavsett ordningen fran API:t', async () => {
    await openOrderList(() => json([order('RO-1001', { Scrapped: 1, Received: 1, Registered: 2 })]))

    const rows = await screen.findAllByRole('row')

    expect(rows[1]).toHaveTextContent('2 Registrerad · 1 Mottagen · 1 Skrotad')
  })

  it('misslyckad ny hamtning visar felet i stallet for den gamla tabellen', async () => {
    let calls = 0
    await openOrderList(() =>
      ++calls === 1 ? json([order('RO-1001', { Registered: 1 })]) : json({ status: 500 }, 500),
    )
    expect(await screen.findByText('RO-1001')).toBeInTheDocument()

    // Användaren kommer tillbaka till fliken, och listan hämtas igen men misslyckas.
    act(() => {
      focusManager.setFocused(false)
      focusManager.setFocused(true)
    })

    expect(await screen.findByRole('alert')).toHaveTextContent('Kunde inte hämta ordrarna')
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
    focusManager.setFocused(undefined)
  })

  it('fel vid hamtning visar Forsok igen som hamtar listan igen', async () => {
    let calls = 0
    const api = await openOrderList(() =>
      ++calls === 1 ? json({ status: 500 }, 500) : json([order('RO-1001', { Registered: 1 })]),
    )

    expect(await screen.findByRole('alert')).toHaveTextContent('Kunde inte hämta ordrarna')
    await userEvent.setup().click(screen.getByRole('button', { name: 'Försök igen' }))

    expect(await screen.findByText('RO-1001')).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(api.callsTo('GET /api/orders')).toBe(2)
  })
})

describe('US-2.1 Ta emot en order', () => {
  const bearing = (
    id: number,
    serialNumber: string,
    status = 'Registered',
    receiptComment: string | null = null,
  ) => ({
    id,
    bearingTypeName: '6205 Spårkullager',
    size: '25x52x15 mm',
    serialNumber,
    status,
    receiptComment,
  })
  const receivingOrder = (bearings: ReturnType<typeof bearing>[], receivedAt: string | null = null) => ({
    id: 7,
    orderNumber: 'RO-1001',
    customerName: 'Nordverk AB',
    contactPerson: 'Anna Andersson',
    customerReference: 'IO-55',
    receivedAt,
    bearings,
  })
  const threeBearings = () => [bearing(1, 'SN-1'), bearing(2, 'SN-2'), bearing(3, 'SN-3')]

  // Inloggad tekniker som söker fram RO-1001 från arbetskön.
  async function openReceiving(handlers: Record<string, Handler>) {
    const api = fakeApi({
      '/api/auth/login': () => tokens('a', 'r'),
      '/api/auth/me': () => user('Tekniker'),
      '/api/bearing-types': () => json([{ id: 1, name: '6205 Spårkullager' }]),
      ...handlers,
    })
    renderApp('/login')
    await logIn()
    const u = userEvent.setup()
    await u.type(await screen.findByLabelText('Ordernummer'), 'RO-1001')
    await u.click(screen.getByRole('button', { name: 'Sök order' }))
    return api
  }

  it('sokningen visar orderns lager med kryssrutor som inte ar ifyllda', async () => {
    await openReceiving({ 'GET /api/orders/by-number/RO-1001': () => json(receivingOrder(threeBearings())) })

    expect(await screen.findByRole('heading', { name: 'Ta emot RO-1001' })).toBeInTheDocument()
    expect(screen.getByText('Nordverk AB')).toBeInTheDocument()
    const boxes = screen.getAllByRole('checkbox')
    expect(boxes).toHaveLength(3)
    boxes.forEach((box) => expect(box).not.toBeChecked())
  })

  it('bekraftad mottagning skickar de avbockade lagren och visar resultatet', async () => {
    const api = await openReceiving({
      'GET /api/orders/by-number/RO-1001': () => json(receivingOrder(threeBearings())),
      'POST /api/orders/7/receive': () =>
        json(
          receivingOrder(
            [bearing(1, 'SN-1', 'Received'), bearing(2, 'SN-2', 'Received'), bearing(3, 'SN-3', 'Missing')],
            '2026-12-12T13:05:00Z',
          ),
        ),
    })
    const u = userEvent.setup()

    await u.click(await screen.findByRole('checkbox', { name: /SN-1/ }))
    await u.click(screen.getByRole('checkbox', { name: /SN-2/ }))
    await u.click(screen.getByRole('button', { name: 'Bekräfta mottagning' }))

    expect(await screen.findByRole('status')).toHaveTextContent('2 mottagna, 1 saknas')
    expect(api.bodySentTo('POST /api/orders/7/receive')).toEqual({
      receivedBearingIds: [1, 2],
      extraBearings: [],
    })
    expect(screen.queryByRole('checkbox')).not.toBeInTheDocument()
    expect(screen.getByRole('row', { name: /SN-3/ })).toHaveTextContent('Saknas')
  })

  it('efter bekraftad mottagning leder en knapp tillbaka till arbetskon', async () => {
    await openReceiving({
      'GET /api/orders/by-number/RO-1001': () => json(receivingOrder([bearing(1, 'SN-1')])),
      'POST /api/orders/7/receive': () =>
        json(receivingOrder([bearing(1, 'SN-1', 'Received')], '2026-12-12T13:05:00Z')),
      'GET /api/bearings/queue': () => json({ mine: [], waiting: [], inProgress: [] }),
    })
    const u = userEvent.setup()
    await u.click(await screen.findByRole('checkbox', { name: /SN-1/ }))
    await u.click(screen.getByRole('button', { name: 'Bekräfta mottagning' }))
    await screen.findByRole('status')

    await u.click(screen.getByRole('link', { name: 'Till arbetskön' }))

    expect(await screen.findByRole('heading', { name: 'Arbetskö' })).toBeInTheDocument()
  })

  it('ett lager som inte stod pa ordern skickas med kommentar', async () => {
    const api = await openReceiving({
      'GET /api/orders/by-number/RO-1001': () => json(receivingOrder([bearing(1, 'SN-1')])),
      'POST /api/orders/7/receive': () =>
        json(
          receivingOrder(
            [bearing(1, 'SN-1', 'Received'), bearing(9, 'SN-9', 'Received', 'Låg överst')],
            '2026-12-12T13:05:00Z',
          ),
        ),
    })
    const u = userEvent.setup()
    await u.click(await screen.findByRole('checkbox', { name: /SN-1/ }))

    await u.click(screen.getByRole('button', { name: 'Lägg till lager som inte stod på ordern' }))
    const extra = screen.getByRole('group', { name: 'Extra lager 1' })
    await u.selectOptions(within(extra).getByLabelText('Lagertyp'), '6205 Spårkullager')
    await u.type(within(extra).getByLabelText('Storlek'), '25x52x15 mm')
    await u.type(within(extra).getByLabelText('Serienummer'), 'SN-9')
    await u.type(within(extra).getByLabelText('Kommentar'), 'Låg överst')
    await u.click(screen.getByRole('button', { name: 'Bekräfta mottagning' }))

    expect(await screen.findByRole('status')).toHaveTextContent('2 mottagna, 0 saknas')
    expect(api.bodySentTo('POST /api/orders/7/receive')).toEqual({
      receivedBearingIds: [1],
      extraBearings: [{ bearingTypeId: 1, size: '25x52x15 mm', serialNumber: 'SN-9', comment: 'Låg överst' }],
    })
  })

  it('serverns fel for ett extra lager visas vid faltet', async () => {
    await openReceiving({
      'GET /api/orders/by-number/RO-1001': () => json(receivingOrder([bearing(1, 'SN-1')])),
      'POST /api/orders/7/receive': () =>
        json(
          { status: 400, errors: { 'extraBearings[0].comment': ['Skriv varför lagret finns med.'] } },
          400,
        ),
    })
    const u = userEvent.setup()
    await u.click(await screen.findByRole('button', { name: 'Lägg till lager som inte stod på ordern' }))

    await u.click(screen.getByRole('button', { name: 'Bekräfta mottagning' }))

    const comment = within(screen.getByRole('group', { name: 'Extra lager 1' })).getByLabelText('Kommentar')
    await screen.findByText('Skriv varför lagret finns med.')
    expect(comment).toHaveAccessibleDescription('Skriv varför lagret finns med.')
  })

  it('ett extra lager har samma hjalptexter som ny returorder', async () => {
    await openReceiving({
      'GET /api/orders/by-number/RO-1001': () => json(receivingOrder([bearing(1, 'SN-1')])),
    })
    const u = userEvent.setup()

    await u.click(await screen.findByRole('button', { name: 'Lägg till lager som inte stod på ordern' }))

    const extra = screen.getByRole('group', { name: 'Extra lager 1' })
    expect(within(extra).getByLabelText('Storlek')).toHaveAccessibleDescription(
      'Innerdiameter × ytterdiameter × bredd, till exempel 25x52x15 mm',
    )
    expect(within(extra).getByLabelText('Serienummer')).toHaveAccessibleDescription(
      'Står på lagret, till exempel NV-D201',
    )
  })

  it('en order som redan ar mottagen visas utan kryssrutor', async () => {
    await openReceiving({
      'GET /api/orders/by-number/RO-1001': () =>
        json(
          receivingOrder(
            [bearing(1, 'SN-1', 'Received'), bearing(2, 'SN-2', 'Missing')],
            '2026-12-12T13:05:00Z',
          ),
        ),
    })

    expect(await screen.findByText(/Ordern togs emot 2026-12-12/)).toBeInTheDocument()
    expect(screen.queryByRole('checkbox')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Bekräfta mottagning' })).not.toBeInTheDocument()
  })

  it('om nagon annan hann forst visas det och sidan laddas om', async () => {
    let lookups = 0
    await openReceiving({
      'GET /api/orders/by-number/RO-1001': () =>
        ++lookups === 1
          ? json(receivingOrder(threeBearings()))
          : json(receivingOrder([bearing(1, 'SN-1', 'Received')], '2026-12-12T13:05:00Z')),
      'POST /api/orders/7/receive': () => json({ status: 409, detail: 'Ordern är redan mottagen.' }, 409),
    })
    const u = userEvent.setup()
    await u.click(await screen.findByRole('checkbox', { name: /SN-1/ }))

    await u.click(screen.getByRole('button', { name: 'Bekräfta mottagning' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Ordern är redan mottagen.')
    expect(await screen.findByText(/Ordern togs emot 2026-12-12/)).toBeInTheDocument()
  })

  it('okant ordernummer visar Ingen order med det numret', async () => {
    await openReceiving({
      'GET /api/orders/by-number/RO-1001': () =>
        json({ status: 404, detail: 'Ingen order med det numret' }, 404),
    })

    expect(await screen.findByRole('alert')).toHaveTextContent('Ingen order med det numret')
  })
})

describe('US-2.4 Arbetskö', () => {
  const card = (
    bearingId: number,
    serialNumber: string,
    daysWaiting: number,
    startedAt: string | null = null,
  ) => ({
    bearingId,
    serialNumber,
    bearingTypeName: '6205 Spårkullager',
    customerName: 'Nordverk AB',
    orderNumber: 'RO-1001',
    receivedAt: '2026-12-05T08:00:00Z',
    daysWaiting,
    startedAt,
  })
  const queue = (mine: ReturnType<typeof card>[], waiting: ReturnType<typeof card>[]) =>
    json({ mine, waiting, inProgress: [] })

  // Inloggad tekniker på arbetskön.
  async function openQueue(handlers: Record<string, Handler>) {
    const api = fakeApi({
      '/api/auth/login': () => tokens('a', 'r'),
      '/api/auth/me': () => user('Tekniker'),
      ...handlers,
    })
    renderApp('/login')
    await logIn()
    return api
  }

  it('kon visar mina paborjade overst och vantande aldst forst med dagar', async () => {
    await openQueue({
      'GET /api/bearings/queue': () =>
        queue([card(1, 'SN-M', 3, '2026-12-10T09:12:00Z')], [card(2, 'SN-A', 5), card(3, 'SN-B', 1)]),
    })

    const mine = await screen.findByRole('region', { name: 'Mina påbörjade' })
    expect(within(mine).getByRole('listitem')).toHaveTextContent('SN-M')
    expect(within(mine).getByRole('button', { name: 'Fortsätt SN-M' })).toBeInTheDocument()
    const waiting = screen.getByRole('region', { name: 'Väntar på inspektion (äldst först)' })
    const cards = within(waiting).getAllByRole('listitem')
    expect(cards[0]).toHaveTextContent('SN-A')
    expect(cards[0]).toHaveTextContent('Väntat 5 dagar')
    expect(cards[0]).toHaveTextContent('Nordverk AB')
    expect(cards[1]).toHaveTextContent('SN-B')
    expect(cards[1]).toHaveTextContent('Väntat 1 dag')
  })

  it('starta skickar anropet och lagret flyttar till mina paborjade', async () => {
    let started = false
    const api = await openQueue({
      'GET /api/bearings/queue': () =>
        started ? queue([card(2, 'SN-A', 5, '2026-12-10T10:00:00Z')], []) : queue([], [card(2, 'SN-A', 5)]),
      'POST /api/bearings/2/start': () => {
        started = true
        return json(card(2, 'SN-A', 5, '2026-12-10T10:00:00Z'))
      },
    })
    const u = userEvent.setup()

    await u.click(await screen.findByRole('button', { name: 'Starta SN-A' }))

    const mine = await screen.findByRole('region', { name: 'Mina påbörjade' })
    expect(within(mine).getByRole('listitem')).toHaveTextContent('SN-A')
    expect(api.callsTo('POST /api/bearings/2/start')).toBe(1)
  })

  it('ett lager som en kollega hann ta visar vem och kon laddas om', async () => {
    const api = await openQueue({
      'GET /api/bearings/queue': () => queue([], [card(2, 'SN-A', 5)]),
      'POST /api/bearings/2/start': () =>
        json({ status: 403, detail: 'Lagret ägs av tekniker2@returspar.example.' }, 403),
    })
    const u = userEvent.setup()

    await u.click(await screen.findByRole('button', { name: 'Starta SN-A' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Lagret ägs av tekniker2@returspar.example.')
    await waitFor(() => expect(api.callsTo('GET /api/bearings/queue')).toBe(2))
  })

  it('en inspektion som paborjades en tidigare dag visar datumet', async () => {
    const today = new Date().toISOString()
    const earlier = new Date(Date.now() - 3 * 24 * 60 * 60 * 1000).toISOString()
    await openQueue({
      'GET /api/bearings/queue': () => queue([card(1, 'SN-I', 0, today), card(2, 'SN-T', 3, earlier)], []),
    })

    const [startedToday, startedEarlier] = within(
      await screen.findByRole('region', { name: 'Mina påbörjade' }),
    ).getAllByRole('listitem')
    expect(startedToday).toHaveTextContent(/Påbörjad \d{2}:\d{2}/)
    expect(startedToday).not.toHaveTextContent(/Påbörjad \d{4}-/)
    // Samma datumformat som i kundens vyer (#91).
    expect(startedEarlier).toHaveTextContent(/Påbörjad \d{1,2} [a-zåäö]{3} \d{2}:\d{2}/)
  })

  it('en tom ko visar att inga lager vantar', async () => {
    await openQueue({ 'GET /api/bearings/queue': () => queue([], []) })

    expect(await screen.findByText('Inga lager väntar på inspektion.')).toBeInTheDocument()
    expect(screen.queryByRole('region', { name: 'Mina påbörjade' })).not.toBeInTheDocument()
  })
})

describe('US-2.2 Registrera beslut', () => {
  const card = {
    bearingId: 7,
    serialNumber: 'SN-7',
    bearingTypeName: '6205 Spårkullager',
    customerName: 'Nordverk AB',
    orderNumber: 'RO-1001',
    receivedAt: '2026-12-05T08:00:00Z',
    daysWaiting: 5,
    startedAt: '2026-12-10T09:12:00Z',
  }
  const bearing = (overrides = {}) => ({
    id: 7,
    serialNumber: 'SN-7',
    size: '25x52x15 mm',
    bearingTypeName: '6205 Spårkullager',
    customerName: 'Nordverk AB',
    orderNumber: 'RO-1001',
    status: 'Received',
    statusChangedAt: '2026-12-05T08:00:00Z',
    receivedAt: '2026-12-05T08:00:00Z',
    startedAt: '2026-12-10T09:12:00Z',
    ownerId: '1',
    ownerEmail: 'tekniker1@returspar.example',
    receiptComment: null,
    currentDecision: null,
    ...overrides,
  })
  const saved = () =>
    json(
      bearing({ status: 'Inspected', currentDecision: { id: 1, damageClass: 2, outcome: 'Refurbish' } }),
      201,
    )

  // Inloggad tekniker som öppnar sitt påbörjade lager från arbetskön med Fortsätt.
  async function openInspection(handlers: Record<string, Handler> = {}) {
    const api = fakeApi({
      '/api/auth/login': () => tokens('a', 'r'),
      '/api/auth/me': () => user('Tekniker'),
      'GET /api/bearings/queue': () => json({ mine: [card], waiting: [], inProgress: [] }),
      'GET /api/bearings/7': () => json(bearing()),
      ...handlers,
    })
    renderApp('/login')
    await logIn()
    const u = userEvent.setup()
    await u.click(await screen.findByRole('button', { name: 'Fortsätt SN-7' }))
    await screen.findByRole('heading', { name: 'Inspektion SN-7' })
    return { api, u }
  }

  const damageClass = (value: string) =>
    within(screen.getByRole('group', { name: 'Skadeklass' })).getByRole('radio', { name: value })
  const outcome = (name: string) =>
    within(screen.getByRole('group', { name: 'Beslut' })).getByRole('radio', { name })
  const damageType = (name: string) =>
    within(screen.getByRole('group', { name: 'Skadetyp' })).getByRole('checkbox', { name })
  const save = () => screen.getByRole('button', { name: 'Spara beslut' })

  it('fortsatt oppnar inspektionen med lagret och ordern', async () => {
    await openInspection()

    expect(screen.getByText('6205 Spårkullager')).toBeInTheDocument()
    expect(screen.getByText('Nordverk AB')).toBeInTheDocument()
    expect(screen.getByText('RO-1001')).toBeInTheDocument()
  })

  it('skadeklassen foreslar ett beslut', async () => {
    const { u } = await openInspection()

    for (const [value, suggested] of [
      ['1', 'Renovera'],
      ['2', 'Renovera'],
      ['3', 'Reparera'],
      ['4', 'Skrota'],
    ]) {
      await u.click(damageClass(value))
      expect(screen.getByText(`Förslag: ${suggested}`)).toBeInTheDocument()
      expect(outcome(suggested)).toBeChecked()
    }
  })

  it('skadeklass 2 med forslaget sparas och teknikern kommer tillbaka till kon', async () => {
    const { api, u } = await openInspection({ 'POST /api/bearings/7/decisions': saved })

    await u.click(damageClass('2'))
    await u.click(save())

    expect(
      await screen.findByRole('region', { name: 'Väntar på inspektion (äldst först)' }),
    ).toBeInTheDocument()
    expect(api.bodySentTo('POST /api/bearings/7/decisions')).toMatchObject({
      damageClass: 2,
      outcome: 'Refurbish',
      damageTypes: [],
    })
    expect(screen.getByRole('status')).toHaveTextContent('Beslut sparat för SN-7')
  })

  it('avvikelse utan motivering visar fel och inget skickas, med motivering sparas den', async () => {
    const { api, u } = await openInspection({ 'POST /api/bearings/7/decisions': saved })

    await u.click(damageClass('4'))
    await u.click(outcome('Renovera'))
    await u.click(save())

    expect(await screen.findByText(/Skriv varför du avviker/)).toBeInTheDocument()
    expect(api.callsTo('POST /api/bearings/7/decisions')).toBe(0)

    await u.type(screen.getByLabelText('Varför avviker du från förslaget?'), 'Bara ytrost')
    await u.click(save())

    await waitFor(() => expect(api.callsTo('POST /api/bearings/7/decisions')).toBe(1))
    expect(api.bodySentTo('POST /api/bearings/7/decisions')).toMatchObject({
      damageClass: 4,
      outcome: 'Refurbish',
      deviationReason: 'Bara ytrost',
    })
  })

  it('utan skadeklass visas valj skadeklass och inget skickas', async () => {
    const { api, u } = await openInspection()

    await u.click(save())

    expect(await screen.findByText(/Välj skadeklass/)).toBeInTheDocument()
    expect(api.callsTo('POST /api/bearings/7/decisions')).toBe(0)
  })

  it('skrota eller reparera utan skadetyp visar fel och inget skickas', async () => {
    const { api, u } = await openInspection()

    await u.click(damageClass('4'))
    await u.click(save())
    expect(await screen.findByText(/Välj minst en skadetyp/)).toBeInTheDocument()

    await u.click(damageClass('3'))
    await u.click(save())
    expect(screen.getByText(/Välj minst en skadetyp/)).toBeInTheDocument()

    expect(api.callsTo('POST /api/bearings/7/decisions')).toBe(0)
  })

  it('skadetyper och bada kommentarerna skickas', async () => {
    const { api, u } = await openInspection({ 'POST /api/bearings/7/decisions': saved })

    await u.click(damageClass('4'))
    await u.click(damageType('Sprickbildning'))
    await u.click(damageType('Korrosion'))
    await u.type(screen.getByLabelText('Kommentar till kunden'), 'Sprickor i ytterringen.')
    await u.type(screen.getByLabelText('Intern kommentar'), 'Kolla härdningen.')
    await u.click(save())

    await waitFor(() => expect(api.callsTo('POST /api/bearings/7/decisions')).toBe(1))
    expect(api.bodySentTo('POST /api/bearings/7/decisions')).toEqual({
      damageClass: 4,
      outcome: 'Scrap',
      damageTypes: ['Cracking', 'Corrosion'],
      deviationReason: null,
      customerComment: 'Sprickor i ytterringen.',
      internalComment: 'Kolla härdningen.',
    })
  })

  it('ett lager som en kollega ager visar vem och inget formular', async () => {
    await openInspection({
      'GET /api/bearings/7': () => json(bearing({ ownerId: '2', ownerEmail: 'tekniker2@returspar.example' })),
    })

    expect(screen.getByText('Lagret ägs av tekniker2@returspar.example.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Spara beslut' })).not.toBeInTheDocument()
  })

  it('ett lager med beslut visar beslutet och inget formular', async () => {
    await openInspection({
      'GET /api/bearings/7': () =>
        json(
          bearing({
            status: 'Inspected',
            currentDecision: {
              id: 1,
              damageClass: 2,
              outcome: 'Refurbish',
              damageTypes: [],
              deviationReason: null,
              customerComment: null,
              internalComment: null,
              decidedAt: '2026-12-10T10:00:00Z',
            },
          }),
        ),
    })

    expect(statusLine()).toHaveTextContent('Inspekterad')
    expect(screen.getByText(/Beslut: Renovera/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Spara beslut' })).not.toBeInTheDocument()
  })
  it('fel fran api visas och teknikern stannar kvar', async () => {
    const { u } = await openInspection({
      'POST /api/bearings/7/decisions': () =>
        json({ status: 403, detail: 'Lagret ägs av tekniker2@returspar.example.' }, 403),
    })

    await u.click(damageClass('1'))
    await u.click(save())

    expect(await screen.findByRole('alert')).toHaveTextContent('Lagret ägs av tekniker2@returspar.example.')
    expect(screen.getByRole('heading', { name: 'Inspektion SN-7' })).toBeInTheDocument()
  })
})

describe('US-2.6 Flytta lagret genom stegen', () => {
  const workCard = {
    bearingId: 8,
    serialNumber: 'SN-8',
    bearingTypeName: '6205 Spårkullager',
    customerName: 'Nordverk AB',
    orderNumber: 'RO-1001',
    status: 'Inspected',
    statusChangedAt: '2026-12-09T10:00:00Z',
    daysInStatus: 1,
  }
  const decision = (outcome: string) => ({
    id: 1,
    damageClass: outcome === 'Scrap' ? 4 : 1,
    outcome,
    damageTypes: outcome === 'Scrap' ? ['Cracking'] : [],
    deviationReason: null,
    customerComment: null,
    internalComment: null,
    decidedAt: '2026-12-09T10:00:00Z',
  })
  const bearing = (status: string, outcome: string) => ({
    id: 8,
    serialNumber: 'SN-8',
    size: '25x52x15 mm',
    bearingTypeName: '6205 Spårkullager',
    customerName: 'Nordverk AB',
    orderNumber: 'RO-1001',
    status,
    statusChangedAt: '2026-12-09T10:00:00Z',
    receivedAt: '2026-12-05T08:00:00Z',
    startedAt: '2026-12-08T09:00:00Z',
    ownerId: '1',
    ownerEmail: 'tekniker1@returspar.example',
    receiptComment: null,
    currentDecision: decision(outcome),
  })

  // Inloggad tekniker som öppnar ett lager från Mina i arbete i kön.
  async function openBearing(handlers: Record<string, Handler>) {
    const api = fakeApi({
      '/api/auth/login': () => tokens('a', 'r'),
      '/api/auth/me': () => user('Tekniker'),
      'GET /api/bearings/queue': () => json({ mine: [], waiting: [], inProgress: [workCard] }),
      ...handlers,
    })
    renderApp('/login')
    await logIn()
    const u = userEvent.setup()
    await u.click(await screen.findByRole('button', { name: 'Öppna SN-8' }))
    await screen.findByRole('heading', { name: 'Inspektion SN-8' })
    return { api, u }
  }

  it('mina i arbete visar lagret med status och dagar i steget', async () => {
    fakeApi({
      '/api/auth/login': () => tokens('a', 'r'),
      '/api/auth/me': () => user('Tekniker'),
      'GET /api/bearings/queue': () => json({ mine: [], waiting: [], inProgress: [workCard] }),
    })
    renderApp('/login')
    await logIn()

    const section = await screen.findByRole('region', { name: 'Mina i arbete' })
    const card = within(section).getByRole('listitem')
    expect(card).toHaveTextContent('SN-8')
    expect(card).toHaveTextContent('Inspekterad')
    expect(card).toHaveTextContent('1 dag i status')
  })

  it('renovera: starta arbete ger under arbete och sedan skicka tillbaka', async () => {
    const { api, u } = await openBearing({
      'GET /api/bearings/8': () => json(bearing('Inspected', 'Refurbish')),
      'POST /api/bearings/8/status': () => json(bearing('InProgress', 'Refurbish')),
    })

    expect(screen.getByText(/Beslut: Renovera/)).toBeInTheDocument()
    expect(statusLine()).toHaveTextContent('Inspekterad sedan')
    // Kort månad utan punkt, som i Q7: 9 dec 11:00.
    expect(statusLine()).not.toHaveTextContent('dec.')
    expect(screen.queryByRole('button', { name: 'Skrota' })).not.toBeInTheDocument()
    await u.click(screen.getByRole('button', { name: 'Starta arbete' }))

    await waitFor(() => expect(statusLine()).toHaveTextContent('Under arbete'))
    expect(api.bodySentTo('POST /api/bearings/8/status')).toEqual({ status: 'InProgress' })
    expect(screen.getByRole('button', { name: 'Skicka tillbaka' })).toBeInTheDocument()
  })

  it('skicka tillbaka kraver en bekraftelse och avslutar lagret', async () => {
    const { api, u } = await openBearing({
      'GET /api/bearings/8': () => json(bearing('InProgress', 'Refurbish')),
      'POST /api/bearings/8/status': () => json(bearing('ReturnedToCustomer', 'Refurbish')),
    })

    await u.click(screen.getByRole('button', { name: 'Skicka tillbaka' }))
    expect(api.callsTo('POST /api/bearings/8/status')).toBe(0)
    await u.click(screen.getByRole('button', { name: 'Bekräfta: Skicka tillbaka' }))

    await waitFor(() => expect(statusLine()).toHaveTextContent('Skickad tillbaka'))
    expect(api.bodySentTo('POST /api/bearings/8/status')).toEqual({ status: 'ReturnedToCustomer' })
    expect(screen.queryByRole('button', { name: /Skicka tillbaka/ })).not.toBeInTheDocument()
  })

  it('skrota gar direkt till skrotad efter en bekraftelse', async () => {
    const { api, u } = await openBearing({
      'GET /api/bearings/8': () => json(bearing('Inspected', 'Scrap')),
      'POST /api/bearings/8/status': () => json(bearing('Scrapped', 'Scrap')),
    })

    expect(screen.queryByRole('button', { name: 'Starta arbete' })).not.toBeInTheDocument()
    await u.click(screen.getByRole('button', { name: 'Skrota' }))
    await u.click(screen.getByRole('button', { name: 'Bekräfta: Skrota' }))

    await waitFor(() => expect(statusLine()).toHaveTextContent('Skrotad'))
    expect(api.bodySentTo('POST /api/bearings/8/status')).toEqual({ status: 'Scrapped' })
  })

  it('fel fran api visas', async () => {
    const { u } = await openBearing({
      'GET /api/bearings/8': () => json(bearing('Inspected', 'Refurbish')),
      'POST /api/bearings/8/status': () =>
        json({ status: 409, detail: 'Lagret SN-8 har redan status InProgress.' }, 409),
    })

    await u.click(screen.getByRole('button', { name: 'Starta arbete' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Lagret SN-8 har redan status InProgress.')
  })
})

describe('US-1.3 Se en order och dess lager', () => {
  const summary = {
    id: 12,
    orderNumber: 'RO-1012',
    customerReference: 'IO-55',
    createdAt: '2026-12-10T09:00:00Z',
    bearingCount: 5,
    statusCounts: { Inspected: 1, Received: 2, Missing: 1 },
  }
  const bearing = (
    id: number,
    serialNumber: string,
    status: string,
    outcome: string | null = null,
    unannounced = false,
  ) => ({
    id,
    serialNumber,
    bearingTypeName: '6205 Spårkullager',
    size: '25x52x15 mm',
    status,
    outcome,
    unannounced,
  })
  const detail = {
    id: 12,
    orderNumber: 'RO-1012',
    customerReference: 'IO-55',
    createdAt: '2026-12-10T09:00:00Z',
    statusCounts: { Inspected: 1, Received: 3, Missing: 1 },
    bearings: [
      bearing(1, 'SN-1', 'Inspected', 'Scrap'),
      bearing(2, 'SN-2', 'Received'),
      bearing(3, 'SN-3', 'Received'),
      bearing(4, 'SN-4', 'Missing'),
      bearing(5, 'SN-X', 'Received', null, true),
    ],
  }

  // Inloggad kund som öppnar ordern från listan.
  async function openOrder(handler: Handler) {
    const api = fakeApi({
      '/api/auth/login': () => tokens('a', 'r'),
      '/api/auth/me': () => user(),
      'GET /api/orders': () => json([summary]),
      'GET /api/orders/12': handler,
    })
    renderApp('/login')
    await logIn()
    const u = userEvent.setup()
    await u.click(await screen.findByRole('link', { name: 'RO-1012' }))
    return { api, u }
  }

  it('visar orderns uppgifter och varje lager med serienummer, status och beslut', async () => {
    await openOrder(() => json(detail))

    expect(await screen.findByRole('heading', { name: 'Order RO-1012' })).toBeInTheDocument()
    expect(screen.getByText(/IO-55/)).toBeInTheDocument()
    // Varje status är en egen etikett (#87). Skiljetecknet läses upp men syns inte.
    expect(screen.getByText('3 Mottagen').closest('.status-counts')).toHaveTextContent(
      '3 Mottagen · 1 Inspekterad · 1 Saknas',
    )
    const rows = screen.getAllByRole('row')
    // Rubrikraden och fem lager, i den ordning API:t skickar dem.
    expect(rows).toHaveLength(6)
    expect(rows[1]).toHaveTextContent('SN-1')
    expect(rows[1]).toHaveTextContent('6205 Spårkullager')
    expect(rows[1]).toHaveTextContent('25x52x15 mm')
    expect(rows[1]).toHaveTextContent('Inspekterad')
    expect(rows[1]).toHaveTextContent('Skrota')
    expect(within(rows[2]).getByRole('cell', { name: '–' })).toBeInTheDocument()
  })

  it('ett lager som inte kom fram visas som saknas', async () => {
    await openOrder(() => json(detail))

    const rows = await screen.findAllByRole('row')
    expect(rows[4]).toHaveTextContent('SN-4')
    expect(rows[4]).toHaveTextContent('Saknas')
  })

  it('ett lager som inte stod pa ordern ar markerat', async () => {
    await openOrder(() => json(detail))

    const rows = await screen.findAllByRole('row')
    expect(rows[5]).toHaveTextContent('SN-X')
    expect(rows[5]).toHaveTextContent('Inte anmält')
    expect(rows[1]).not.toHaveTextContent('Inte anmält')
  })

  it('medan ordern hamtas finns lanken tillbaka', async () => {
    // Svaret kommer aldrig, så sidan stannar i laddningsläget.
    await openOrder((() => new Promise<Response>(() => {})) as unknown as Handler)

    expect(await screen.findByText('Hämtar ordern…')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Tillbaka till ordrarna' })).toBeInTheDocument()
  })

  it('en order som inte finns visar att den inte finns', async () => {
    await openOrder(() => json({ status: 404, detail: 'Ordern finns inte' }, 404))

    expect(await screen.findByRole('alert')).toHaveTextContent('Ordern finns inte')
    expect(screen.getByRole('link', { name: 'Tillbaka till ordrarna' })).toBeInTheDocument()
  })

  it('fel vid hamtning kan forsokas igen', async () => {
    let calls = 0
    const { api, u } = await openOrder(() => (++calls === 1 ? json({ status: 500 }, 500) : json(detail)))

    expect(await screen.findByRole('alert')).toHaveTextContent('Kunde inte hämta ordern')
    await u.click(screen.getByRole('button', { name: 'Försök igen' }))

    expect(await screen.findByRole('heading', { name: 'Order RO-1012' })).toBeInTheDocument()
    expect(api.callsTo('GET /api/orders/12')).toBe(2)
  })
})

describe('US-1.4 Se beslut, skäl och tidslinje för ett lager', () => {
  const order = {
    id: 12,
    orderNumber: 'RO-1012',
    customerReference: null,
    createdAt: '2026-12-10T09:00:00Z',
    statusCounts: { Scrapped: 1, Received: 1 },
    bearings: [
      {
        id: 1,
        serialNumber: 'SN-1',
        bearingTypeName: '6205 Spårkullager',
        size: '25x52x15 mm',
        status: 'Scrapped',
        outcome: 'Scrap',
        unannounced: false,
      },
      {
        id: 2,
        serialNumber: 'SN-2',
        bearingTypeName: '6205 Spårkullager',
        size: '25x52x15 mm',
        status: 'Received',
        outcome: null,
        unannounced: false,
      },
    ],
  }
  const scrapped = {
    id: 1,
    serialNumber: 'SN-1',
    bearingTypeName: '6205 Spårkullager',
    size: '25x52x15 mm',
    orderNumber: 'RO-1012',
    status: 'Scrapped',
    decision: {
      outcome: 'Scrap',
      damageClass: 4,
      damageTypes: ['Cracking', 'Corrosion'],
      customerComment: 'Spricka i ytterringen',
      decidedAt: '2026-12-10T13:00:00Z',
    },
    decisionChanged: false,
    timeline: [
      { status: 'Registered', changedAt: '2026-12-08T09:00:00Z' },
      { status: 'Received', changedAt: '2026-12-09T10:00:00Z' },
      { status: 'Inspected', changedAt: '2026-12-10T13:00:00Z' },
      { status: 'Scrapped', changedAt: '2026-12-10T15:00:00Z' },
    ],
  }

  // Inloggad kund som öppnar ordern och sedan lagret.
  async function openBearing(serialNumber: string, handlers: Record<string, Handler>) {
    const api = fakeApi({
      '/api/auth/login': () => tokens('a', 'r'),
      '/api/auth/me': () => user(),
      'GET /api/orders': () => json([{ ...order, bearingCount: 2 }]),
      'GET /api/orders/12': () => json(order),
      ...handlers,
    })
    renderApp('/login')
    await logIn()
    const u = userEvent.setup()
    await u.click(await screen.findByRole('link', { name: 'RO-1012' }))
    await u.click(await screen.findByRole('link', { name: serialNumber }))
    return { api, u }
  }

  it('ett skrotat lager visar beslutet, skadeklassen, skadetyperna och kommentaren till kunden', async () => {
    await openBearing('SN-1', { 'GET /api/orders/12/bearings/1': () => json(scrapped) })

    expect(await screen.findByRole('heading', { name: 'Lager SN-1' })).toBeInTheDocument()
    expect(screen.getByText('Beslut: Skrota')).toBeInTheDocument()
    // Datumet står i mindre text under utfallet (#89).
    expect(screen.getByText(/Fattat 10 dec \d\d:\d\d/)).toBeInTheDocument()
    expect(screen.getByText(/Skadeklass 4/)).toBeInTheDocument()
    expect(screen.getByText(/Sprickbildning, Korrosion/)).toBeInTheDocument()
    expect(screen.getByText(/Spricka i ytterringen/)).toBeInTheDocument()
  })

  it('tidslinjen visar alla steg med datum och tid, aldst forst', async () => {
    await openBearing('SN-1', { 'GET /api/orders/12/bearings/1': () => json(scrapped) })

    const timeline = await screen.findByRole('list', { name: 'Tidslinje' })
    const steps = within(timeline).getAllByRole('listitem')
    expect(steps.map((s) => s.textContent?.split(' ')[0])).toEqual([
      'Registrerad',
      'Mottagen',
      'Inspekterad',
      'Skrotad',
    ])
    expect(steps[1]).toHaveTextContent(/9 dec \d\d:\d\d/)
    expect(steps[1]).not.toHaveTextContent('dec.')
  })

  it('ett lager utan beslut visar att beslutet inte ar fattat', async () => {
    await openBearing('SN-2', {
      'GET /api/orders/12/bearings/2': () =>
        json({
          ...scrapped,
          id: 2,
          serialNumber: 'SN-2',
          status: 'Received',
          decision: null,
          timeline: scrapped.timeline.slice(0, 2),
        }),
    })

    expect(await screen.findByText('Inget beslut än')).toBeInTheDocument()
    expect(within(screen.getByRole('list', { name: 'Tidslinje' })).getAllByRole('listitem')).toHaveLength(2)
  })

  it('ett lager som inte finns visar det och lanken tillbaka till ordern', async () => {
    await openBearing('SN-1', {
      'GET /api/orders/12/bearings/1': () => json({ status: 404, detail: 'Lagret finns inte' }, 404),
    })

    expect(await screen.findByRole('alert')).toHaveTextContent('Lagret finns inte')
    expect(screen.getByRole('link', { name: 'Tillbaka till ordern' })).toHaveAttribute('href', '/ordrar/12')
  })

  it('medan lagret hamtas finns lanken tillbaka till ordern', async () => {
    await openBearing('SN-1', {
      'GET /api/orders/12/bearings/1': (() => new Promise<Response>(() => {})) as unknown as Handler,
    })

    expect(await screen.findByText('Hämtar lagret…')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Tillbaka till ordern' })).toBeInTheDocument()
  })
})

// Översiktens svar. Mätvärde 2 har ett eget standardvärde så att varje test bara anger det det prövar.
const followedInApp = (percent: number | null, followed: number, orders: number) => ({
  periodDays: 30,
  percent,
  followed,
  orders,
})

describe('US-3.1 Medianledtid', () => {
  const dashboard = (toDecision: object, toReturned: object, followed = followedInApp(null, 0, 0)) =>
    json({ leadTime: { periodDays: 30, toDecision, toReturned }, followedInApp: followed })

  // Inloggad centrumchef som landar på översikten.
  async function openOverview(handler: Handler) {
    const api = fakeApi({
      '/api/auth/login': () => tokens('a', 'r'),
      '/api/auth/me': () => user('Centrumchef'),
      'GET /api/dashboard': handler,
    })
    renderApp('/login')
    await logIn()
    expect(await screen.findByRole('heading', { name: 'Översikt' })).toBeInTheDocument()
    return api
  }

  it('visar medianen till beslut och till skickad tillbaka med antal lager', async () => {
    await openOverview(() => dashboard({ medianDays: 3, count: 5 }, { medianDays: 6.25, count: 3 }))

    const toDecision = await screen.findByRole('region', { name: 'Ledtid, mottaget till beslut' })
    expect(toDecision).toHaveTextContent('3,0 dagar')
    expect(toDecision).toHaveTextContent('median senaste 30 dagarna, 5 lager')
    const toReturned = screen.getByRole('region', { name: 'Mottaget till skickad tillbaka' })
    expect(toReturned).toHaveTextContent('6,3 dagar')
    expect(toReturned).toHaveTextContent('3 lager')
  })

  it('for lite data visas for varje matt for sig', async () => {
    await openOverview(() => dashboard({ medianDays: 2, count: 4 }, { medianDays: null, count: 1 }))

    expect(await screen.findByRole('region', { name: 'Ledtid, mottaget till beslut' })).toHaveTextContent(
      '2,0 dagar',
    )
    expect(screen.getByRole('region', { name: 'Mottaget till skickad tillbaka' })).toHaveTextContent(
      'För lite data',
    )
  })

  it('visar att oversikten hamtas', async () => {
    await openOverview((() => new Promise(() => {})) as unknown as Handler)

    expect(await screen.findByText('Hämtar översikten…')).toBeInTheDocument()
  })

  it('matvarde 2 visar andelen ordrar som foljs i appen', async () => {
    await openOverview(() =>
      dashboard({ medianDays: 3, count: 5 }, { medianDays: null, count: 0 }, followedInApp(200 / 3, 2, 3)),
    )

    const followed = await screen.findByRole('region', { name: 'Ordrar som följs i appen' })
    expect(followed).toHaveTextContent('66 %')
    expect(followed).toHaveTextContent('2 av 3 ordrar senaste 30 dagarna')
  })

  // Målet är minst 80 %, så 79,6 % får inte se ut att nå det.
  it('matvarde 2 avrundas nedat', async () => {
    await openOverview(() =>
      dashboard({ medianDays: 3, count: 5 }, { medianDays: null, count: 0 }, followedInApp(79.6, 199, 250)),
    )

    expect(await screen.findByRole('region', { name: 'Ordrar som följs i appen' })).toHaveTextContent('79 %')
  })

  it('matvarde 2 med for fa ordrar visar for lite data', async () => {
    await openOverview(() =>
      dashboard({ medianDays: 3, count: 5 }, { medianDays: null, count: 0 }, followedInApp(null, 1, 2)),
    )

    const followed = await screen.findByRole('region', { name: 'Ordrar som följs i appen' })
    expect(followed).toHaveTextContent('För lite data')
    expect(followed).toHaveTextContent('1 av 2 ordrar senaste 30 dagarna')
  })

  it('fel vid hamtning kan forsokas igen', async () => {
    let calls = 0
    const api = await openOverview(() =>
      ++calls === 1
        ? json({ status: 500 }, 500)
        : dashboard({ medianDays: 3, count: 5 }, { medianDays: null, count: 0 }),
    )

    expect(await screen.findByRole('alert')).toHaveTextContent('Kunde inte hämta översikten')
    await userEvent.setup().click(screen.getByRole('button', { name: 'Försök igen' }))

    expect(await screen.findByText('3,0 dagar')).toBeInTheDocument()
    expect(api.callsTo('GET /api/dashboard')).toBe(2)
  })
})

describe('US-3.3 Materialbesparing', () => {
  const steel = (customerName: string, month: string, kg: number) => ({ customerName, month, kg })

  it('oversikten visar sparat stal per kund och manad', async () => {
    fakeApi({
      '/api/auth/login': () => tokens('a', 'r'),
      '/api/auth/me': () => user('Centrumchef'),
      'GET /api/dashboard': () =>
        json({
          leadTime: {
            periodDays: 30,
            toDecision: { medianDays: 3, count: 5 },
            toReturned: { medianDays: null, count: 0 },
          },
          followedInApp: followedInApp(null, 0, 0),
        }),
      'GET /api/saved-steel': () =>
        json([steel('Nordverk AB', '2026-12', 14), steel('Bergsbruket AB', '2026-11', 0.091)]),
    })
    renderApp('/login')
    await logIn()

    const table = await screen.findByRole('table', { name: 'Sparat stål' })
    expect(
      within(table)
        .getAllByRole('columnheader')
        .map((h) => h.textContent),
    ).toEqual(['Kund', 'Månad', 'Kilo'])
    const rows = within(table).getAllByRole('row').slice(1)
    expect(rows.map((r) => r.textContent)).toEqual([
      'Nordverk ABdec 202614,0 kg',
      'Bergsbruket ABnov 20260,1 kg',
    ])
  })

  // Inloggad kund som landar på Mina ordrar.
  async function openOrderListWithSteel(savedSteel: Handler) {
    fakeApi({
      '/api/auth/login': () => tokens('a', 'r'),
      '/api/auth/me': () => user(),
      'GET /api/orders': () => json([]),
      'GET /api/saved-steel': savedSteel,
    })
    renderApp('/login')
    await logIn()
    expect(await screen.findByRole('heading', { name: 'Mina ordrar' })).toBeInTheDocument()
  }

  it('kunden ser sitt foretags besparing senaste manaden och tolv manader', async () => {
    await openOrderListWithSteel(() =>
      json([steel('Nordverk AB', '2026-12', 14), steel('Nordverk AB', '2026-10', 18.5)]),
    )

    expect(
      await screen.findByText('Sparat stål: 14,0 kg i december 2026 · 32,5 kg senaste 12 månaderna'),
    ).toBeInTheDocument()
  })

  it('utan besparing star det att inget stal sparats an', async () => {
    await openOrderListWithSteel(() => json([]))

    expect(await screen.findByText('Inget sparat stål än')).toBeInTheDocument()
  })
})
