// Startvyerna för teknikern och centrumchefen. Innehållet kommer med sina egna storyer:
// arbetskön (US-2.x) och översikten (US-3.x). Kundens orderlista ligger i orders/OrderListPage.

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
