import { useState, type FormEvent } from 'react'
import { useLocation, useNavigate } from 'react-router'
import { WorkQueue } from '../workqueue/WorkQueue'

// Teknikerns startvy. Centrumchefens översikt ligger i dashboard/OverviewPage och kundens orderlista i
// orders/OrderListPage.

export function WorkQueuePage() {
  const navigate = useNavigate()
  const [orderNumber, setOrderNumber] = useState('')
  // US-2.2: inspektionssidan skickar tillbaka teknikern hit med serienumret för det sparade beslutet.
  const saved = (useLocation().state as { savedSerialNumber?: string } | null)?.savedSerialNumber

  // US-2.1: teknikern skriver ordernumret från följesedeln i paketet.
  function handleSubmit(event: FormEvent) {
    event.preventDefault()
    const trimmed = orderNumber.trim()
    if (trimmed) navigate(`/mottagning/${encodeURIComponent(trimmed)}`)
  }

  return (
    <main>
      <h1>Arbetskö</h1>
      {saved && (
        <p role="status" className="notice-success">
          Beslut sparat för {saved}.
        </p>
      )}

      <form onSubmit={handleSubmit} className="receive-search">
        <h2>Ta emot order</h2>
        {/* Fältet och knappen på en rad, under varandra på mobil (#91). */}
        <div className="receive-search-row">
          <div className="field">
            <label htmlFor="receive-order-number">Ordernummer</label>
            <input
              id="receive-order-number"
              placeholder="RO-1001"
              value={orderNumber}
              onChange={(e) => setOrderNumber(e.target.value)}
            />
          </div>
          <button type="submit">Sök order</button>
        </div>
      </form>

      <WorkQueue />
    </main>
  )
}
