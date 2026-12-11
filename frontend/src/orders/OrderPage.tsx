import { useQuery } from '@tanstack/react-query'
import { Link, useParams } from 'react-router'
import { ApiError } from '../api/client'
import { useAuth } from '../auth/auth'
import { Loading } from '../ui/Loading'
import { StatusBadge, StatusCounts } from '../ui/StatusBadge'
import { outcomeLabel, type Outcome } from './outcome'
import { type BearingStatus } from './status'

type OrderBearing = {
  id: number
  serialNumber: string
  bearingTypeName: string
  size: string
  status: BearingStatus
  outcome: Outcome | null
  unannounced: boolean
}
type OrderDetail = {
  id: number
  orderNumber: string
  customerReference: string | null
  createdAt: string
  statusCounts: Record<string, number>
  bearings: OrderBearing[]
}

// Vy 3 Ordervy (US-1.3, UC-4 steg 3). Kunden ser varje lager med status och beslut. Ett annat företags
// order svarar API:t på som om den inte fanns (UC-4 3a).
export function OrderPage() {
  const { orderId = '' } = useParams()
  const { authFetch } = useAuth()

  const order = useQuery({
    queryKey: ['order', orderId],
    queryFn: () => authFetch<OrderDetail>(`/api/orders/${encodeURIComponent(orderId)}`),
  })

  const back = <Link to="/ordrar">Tillbaka till ordrarna</Link>

  if (order.isPending) {
    return (
      <main>
        <Loading text="Hämtar ordern…" />
        {back}
      </main>
    )
  }

  if (order.isError) {
    const notFound = order.error instanceof ApiError && order.error.status === 404
    return (
      <main>
        <h1>Order</h1>
        <div role="alert">
          <p>{notFound ? 'Ordern finns inte' : 'Kunde inte hämta ordern'}</p>
          {!notFound && (
            <button type="button" onClick={() => void order.refetch()}>
              Försök igen
            </button>
          )}
        </div>
        {back}
      </main>
    )
  }

  const { orderNumber, customerReference, createdAt, statusCounts, bearings } = order.data
  return (
    <main>
      <h1>Order {orderNumber}</h1>
      <p>
        Referens {customerReference ?? '–'} · Skickad {new Date(createdAt).toLocaleDateString('sv-SE')}
      </p>
      <p>
        <StatusCounts counts={statusCounts} />
      </p>

      <table className="order-table">
        <thead>
          <tr>
            <th scope="col">Serienummer</th>
            <th scope="col">Lagertyp</th>
            <th scope="col">Storlek</th>
            <th scope="col">Status</th>
            <th scope="col">Beslut</th>
          </tr>
        </thead>
        <tbody>
          {bearings.map((bearing) => (
            <tr key={bearing.id}>
              <td>
                <Link to={`/ordrar/${order.data.id}/lager/${bearing.id}`}>{bearing.serialNumber}</Link>
                {bearing.unannounced && <span className="unannounced"> Inte anmält</span>}
              </td>
              <td>{bearing.bearingTypeName}</td>
              <td>{bearing.size}</td>
              <td>
                <StatusBadge status={bearing.status} />
              </td>
              <td>{bearing.outcome ? outcomeLabel(bearing.outcome) : '–'}</td>
            </tr>
          ))}
        </tbody>
      </table>
      {back}
    </main>
  )
}
