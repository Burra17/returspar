// Startvyerna för varje roll. Innehållet kommer med sina egna storyer:
// orderlistan (US-1.2), arbetskön (US-2.x) och översikten (US-3.x).

export function OrderListPage() {
  return (
    <main>
      <h1>Mina ordrar</h1>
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
