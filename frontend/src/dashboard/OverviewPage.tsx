import { useQuery } from '@tanstack/react-query'
import { useId } from 'react'
import { useAuth } from '../auth/auth'
import { SavedSteelTable } from '../savedsteel/SavedSteelTable'
import { Loading } from '../ui/Loading'

type Median = { medianDays: number | null; count: number }

type FollowedInApp = { periodDays: number; percent: number | null; followed: number; orders: number }

type Dashboard = {
  leadTime: { periodDays: number; toDecision: Median; toReturned: Median }
  followedInApp: FollowedInApp
}

const days = new Intl.NumberFormat('sv-SE', { minimumFractionDigits: 1, maximumFractionDigits: 1 })
// Nedåt, så att 79,6 % inte ser ut att nå målet minst 80 % (docs/06, mätvärde 2).
const wholePercent = new Intl.NumberFormat('sv-SE', { maximumFractionDigits: 0, roundingMode: 'floor' })

// Vy 6 Översikt (UC-5). US-3.1 visar ledtiderna och mätvärde 2 andelen ordrar som följs i appen. US-3.2 och
// US-3.4 lägger till sina tal här.
export function OverviewPage() {
  const { authFetch } = useAuth()
  const dashboard = useQuery({
    queryKey: ['dashboard'],
    queryFn: () => authFetch<Dashboard>('/api/dashboard'),
  })

  return (
    <main>
      <h1>Översikt</h1>
      {dashboard.isPending && <Loading text="Hämtar översikten…" />}
      {dashboard.isError && (
        <div role="alert">
          <p>Kunde inte hämta översikten</p>
          <button type="button" onClick={() => void dashboard.refetch()}>
            Försök igen
          </button>
        </div>
      )}
      {dashboard.data && (
        <div className="figures">
          <LeadTimeFigures leadTime={dashboard.data.leadTime} />
          <FollowedInAppFigure followedInApp={dashboard.data.followedInApp} />
        </div>
      )}
      <SavedSteelTable />
    </main>
  )
}

// US-3.1: huvudmåttet och andrahandsmåttet bredvid varandra (svar 9).
function LeadTimeFigures({ leadTime }: { leadTime: Dashboard['leadTime'] }) {
  return (
    <>
      <LeadTimeFigure
        title="Ledtid, mottaget till beslut"
        median={leadTime.toDecision}
        periodDays={leadTime.periodDays}
      />
      <LeadTimeFigure
        title="Mottaget till skickad tillbaka"
        median={leadTime.toReturned}
        periodDays={leadTime.periodDays}
      />
    </>
  )
}

function LeadTimeFigure({
  title,
  median,
  periodDays,
}: {
  title: string
  median: Median
  periodDays: number
}) {
  return (
    <Figure
      title={title}
      value={median.medianDays === null ? null : `${days.format(median.medianDays)} dagar`}
      basis={`median senaste ${periodDays} dagarna, ${median.count} lager`}
    />
  )
}

// Mätvärde 2: ordrar som kunden har öppnat i appen, av dem som tagits emot under perioden.
function FollowedInAppFigure({ followedInApp }: { followedInApp: FollowedInApp }) {
  return (
    <Figure
      title="Ordrar som följs i appen"
      value={followedInApp.percent === null ? null : `${wholePercent.format(followedInApp.percent)} %`}
      basis={`${followedInApp.followed} av ${followedInApp.orders} ordrar senaste ${followedInApp.periodDays} dagarna`}
    />
  )
}

// Ett stort tal med vad det bygger på. Null betyder för lite underlag för att säga något (UC-5 2b).
function Figure({ title, value, basis }: { title: string; value: string | null; basis: string }) {
  const id = useId()
  return (
    <section className="figure" aria-labelledby={id}>
      <h2 id={id}>{title}</h2>
      <p className="figure-value">{value ?? 'För lite data'}</p>
      <p>{basis}</p>
    </section>
  )
}
