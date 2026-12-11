import { useQuery } from '@tanstack/react-query'
import { useId } from 'react'
import { useAuth } from '../auth/auth'
import { SavedSteelTable } from '../savedsteel/SavedSteelTable'

type Median = { medianDays: number | null; count: number }

type Dashboard = {
  leadTime: { periodDays: number; toDecision: Median; toReturned: Median }
}

const days = new Intl.NumberFormat('sv-SE', { minimumFractionDigits: 1, maximumFractionDigits: 1 })

// Vy 6 Översikt (UC-5). US-3.1 visar ledtiderna; US-3.2–3.4 lägger till sina tal här.
export function OverviewPage() {
  const { authFetch } = useAuth()
  const dashboard = useQuery({
    queryKey: ['dashboard'],
    queryFn: () => authFetch<Dashboard>('/api/dashboard'),
  })

  return (
    <main>
      <h1>Översikt</h1>
      {dashboard.isPending && <p>Hämtar översikten…</p>}
      {dashboard.isError && (
        <div role="alert">
          <p>Kunde inte hämta översikten</p>
          <button type="button" onClick={() => void dashboard.refetch()}>
            Försök igen
          </button>
        </div>
      )}
      {dashboard.data && <LeadTimeFigures leadTime={dashboard.data.leadTime} />}
      <SavedSteelTable />
    </main>
  )
}

// US-3.1: huvudmåttet och andrahandsmåttet bredvid varandra (svar 9).
function LeadTimeFigures({ leadTime }: { leadTime: Dashboard['leadTime'] }) {
  return (
    <div className="figures">
      <Figure
        title="Ledtid, mottaget till beslut"
        median={leadTime.toDecision}
        periodDays={leadTime.periodDays}
      />
      <Figure
        title="Mottaget till skickad tillbaka"
        median={leadTime.toReturned}
        periodDays={leadTime.periodDays}
      />
    </div>
  )
}

// Ett stort tal med vad det bygger på. Med för få lager säger medianen inget (UC-5 2b).
function Figure({ title, median, periodDays }: { title: string; median: Median; periodDays: number }) {
  const id = useId()
  return (
    <section className="figure" aria-labelledby={id}>
      <h2 id={id}>{title}</h2>
      {median.medianDays === null ? (
        <p className="figure-value">För lite data</p>
      ) : (
        <p className="figure-value">{days.format(median.medianDays)} dagar</p>
      )}
      <p>
        median senaste {periodDays} dagarna, {median.count} lager
      </p>
    </section>
  )
}
