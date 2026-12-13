import { useQuery } from '@tanstack/react-query'
import { Link, useLocation } from 'react-router'
import { useAuth } from '../auth/auth'
import { SavedSteelSummary } from '../savedsteel/SavedSteelSummary'
import { Loading } from '../ui/Loading'
import { StatusCounts } from '../ui/StatusBadge'

type OrderSummary = {
  id: number
  orderNumber: string
  customerReference: string | null
  createdAt: string
  bearingCount: number
  statusCounts: Record<string, number>
}

// Vy 2 Orderlista (US-1.2). API:t skickar bara det egna företagets ordrar, nyast först.
export function OrderListPage() {
  const { authFetch } = useAuth()
  // Ordernumret skickas med från formuläret när en ny order är sparad (US-1.1).
  const created = (useLocation().state as { createdOrderNumber?: string } | null)?.createdOrderNumber

  const orders = useQuery({
    queryKey: ['orders'],
    queryFn: () => authFetch<OrderSummary[]>('/api/orders'),
  })

  return (
    <main>
      <div className="page-header">
        <h1>Mina ordrar</h1>
        <Link to="/ordrar/ny" className="button">
          Ny returorder
        </Link>
      </div>
      {created && (
        <p role="status" className="notice-success">
          Ordern {created} är skickad.
        </p>
      )}
      <SavedSteelSummary />

      {orders.isPending && <Loading text="Laddar ordrar…" />}

      {orders.isError && (
        <div role="alert">
          <p>Kunde inte hämta ordrarna.</p>
          <button type="button" onClick={() => orders.refetch()}>
            Försök igen
          </button>
        </div>
      )}

      {!orders.isError && orders.data?.length === 0 && (
        <div>
          <p>Inga ordrar än</p>
          <Link to="/ordrar/ny">Skapa din första</Link>
        </div>
      )}

      {!orders.isError && orders.data && orders.data.length > 0 && (
        <div className="table-scroll">
          <table className="order-table">
            <thead>
              <tr>
                <th scope="col">Ordernummer</th>
                <th scope="col">Referens</th>
                <th scope="col">Skickad</th>
                <th scope="col">Lager</th>
                <th scope="col">Status</th>
              </tr>
            </thead>
            <tbody>
              {orders.data.map((order) => (
                <tr key={order.id}>
                  <td>
                    <Link to={`/ordrar/${order.id}`}>{order.orderNumber}</Link>
                  </td>
                  <td>{order.customerReference ?? '–'}</td>
                  <td>{new Date(order.createdAt).toLocaleDateString('sv-SE')}</td>
                  <td>{order.bearingCount}</td>
                  <td>
                    <StatusCounts counts={order.statusCounts} />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </main>
  )
}
