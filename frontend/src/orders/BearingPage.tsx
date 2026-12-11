import { useQuery } from '@tanstack/react-query'
import { Link, useParams } from 'react-router'
import { ApiError } from '../api/client'
import { useAuth } from '../auth/auth'
import { Loading } from '../ui/Loading'
import { StatusBadge } from '../ui/StatusBadge'
import { formatDateTime } from './dateTime'
import { damageTypeLabel, type DamageType } from './damageType'
import { outcomeLabel, type Outcome } from './outcome'
import { statusLabel, type BearingStatus } from './status'

type CustomerBearing = {
  id: number
  serialNumber: string
  bearingTypeName: string
  size: string
  orderNumber: string
  status: BearingStatus
  decision: {
    outcome: Outcome
    damageClass: number
    damageTypes: DamageType[]
    customerComment: string | null
    decidedAt: string
  } | null
  decisionChanged: boolean
  timeline: { status: BearingStatus; changedAt: string }[]
}

// Vy 4 Lagrets detaljvy (US-1.4, UC-4 steg 4). Beslut och skäl överst, tidslinjen under. API:t skickar
// inget av det interna (MB-2), så sidan kan visa allt den får.
export function BearingPage() {
  const { orderId = '', bearingId = '' } = useParams()
  const { authFetch } = useAuth()

  const bearing = useQuery({
    queryKey: ['order', orderId, 'bearing', bearingId],
    queryFn: () =>
      authFetch<CustomerBearing>(
        `/api/orders/${encodeURIComponent(orderId)}/bearings/${encodeURIComponent(bearingId)}`,
      ),
  })

  const back = <Link to={`/ordrar/${encodeURIComponent(orderId)}`}>Tillbaka till ordern</Link>

  if (bearing.isPending) {
    return (
      <main>
        <Loading text="Hämtar lagret…" />
        {back}
      </main>
    )
  }

  if (bearing.isError) {
    const notFound = bearing.error instanceof ApiError && bearing.error.status === 404
    return (
      <main>
        <h1>Lager</h1>
        <div role="alert">
          <p>{notFound ? 'Lagret finns inte' : 'Kunde inte hämta lagret'}</p>
          {!notFound && (
            <button type="button" onClick={() => void bearing.refetch()}>
              Försök igen
            </button>
          )}
        </div>
        {back}
      </main>
    )
  }

  const { serialNumber, bearingTypeName, size, orderNumber, status, decision, decisionChanged, timeline } =
    bearing.data
  return (
    <main>
      <h1>Lager {serialNumber}</h1>
      <p>
        {bearingTypeName} · {size} · Order {orderNumber}
      </p>
      <p>
        Status: <StatusBadge status={status} />
      </p>

      <section className="decision-summary" aria-label="Beslut">
        {decision ? (
          <>
            <p>
              Beslut: {outcomeLabel(decision.outcome)}, fattat {formatDateTime(decision.decidedAt)}
              {decisionChanged && ' (beslutet har ändrats)'}
            </p>
            <p>Skadeklass {decision.damageClass}</p>
            {decision.damageTypes.length > 0 && (
              <p>Skadetyp: {decision.damageTypes.map(damageTypeLabel).join(', ')}</p>
            )}
            {decision.customerComment && <p>Kommentar: {decision.customerComment}</p>}
          </>
        ) : (
          <p>Inget beslut än</p>
        )}
      </section>

      <h2>Tidslinje</h2>
      <ol className="timeline" aria-label="Tidslinje">
        {timeline.map((step) => (
          <li key={`${step.status}-${step.changedAt}`}>
            {statusLabel(step.status)} <time dateTime={step.changedAt}>{formatDateTime(step.changedAt)}</time>
          </li>
        ))}
      </ol>
      {back}
    </main>
  )
}
