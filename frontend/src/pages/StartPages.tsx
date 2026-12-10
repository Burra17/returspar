import { Link, useLocation } from 'react-router'

// Startvyerna för varje roll. Innehållet kommer med sina egna storyer:
// orderlistan (US-1.2), arbetskön (US-2.x) och översikten (US-3.x).

export function OrderListPage() {
  // Ordernumret skickas med från formuläret när en ny order är sparad (US-1.1).
  const created = (useLocation().state as { createdOrderNumber?: string } | null)?.createdOrderNumber

  return (
    <main>
      <h1>Mina ordrar</h1>
      {created && <p role="status">Ordern {created} är skickad.</p>}
      <Link to="/ordrar/ny">Ny returorder</Link>
      <p>Här visas ditt företags returordrar.</p>
    </main>
  )
}

export function WorkQueuePage() {
  return (
    <main>
      <h1>Arbetskö</h1>
      <p>Här visas lagren som väntar på dig.</p>
    </main>
  )
}

export function OverviewPage() {
  return (
    <main>
      <h1>Översikt</h1>
      <p>Här visas centrets lager och sparat stål.</p>
    </main>
  )
}
