import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useId, type ReactNode } from 'react'
import { ApiError, errorMessage } from '../api/client'
import { useAuth } from '../auth/auth'

type QueueCard = {
  bearingId: number
  serialNumber: string
  bearingTypeName: string
  customerName: string
  orderNumber: string
  receivedAt: string
  daysWaiting: number
  startedAt: string | null
}
type Queue = { mine: QueueCard[]; waiting: QueueCard[] }

const queueKey = ['work-queue']
const days = (count: number) => (count === 1 ? '1 dag' : `${count} dagar`)

// Bara klockslaget om inspektionen påbörjades idag, annars datum och klockslag (2026-12-09 14:30).
function formatStarted(iso: string) {
  const started = new Date(iso)
  const time = started.toLocaleTimeString('sv-SE', { hour: '2-digit', minute: '2-digit' })
  const isToday = started.toDateString() === new Date().toDateString()
  return isToday ? time : `${started.toLocaleDateString('sv-SE')} ${time}`
}

// Vy 5 Arbetskö (US-2.4). Stora kort, eftersom teknikern ofta har handskar på sig (skiss 02). Mina
// påbörjade överst, sedan lagren som väntar, äldst först så att ledtiden hålls nere.
export function WorkQueue() {
  const { authFetch } = useAuth()
  const queryClient = useQueryClient()

  const queue = useQuery({
    queryKey: queueKey,
    queryFn: () => authFetch<Queue>('/api/bearings/queue'),
  })

  const start = useMutation({
    mutationFn: (bearingId: number) =>
      authFetch<QueueCard>(`/api/bearings/${bearingId}/start`, { method: 'POST' }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: queueKey }),
    // 403 eller 409: en kollega hann före. Hämta kön igen så att lagret försvinner från listan.
    onError: (error) => {
      if (error instanceof ApiError && (error.status === 403 || error.status === 409)) {
        void queryClient.invalidateQueries({ queryKey: queueKey })
      }
    },
  })

  if (queue.isPending) return <p>Laddar kön…</p>

  if (queue.isError) {
    return (
      <div role="alert">
        <p>Kunde inte hämta kön.</p>
        <button type="button" onClick={() => void queue.refetch()}>
          Försök igen
        </button>
      </div>
    )
  }

  const { mine, waiting } = queue.data
  return (
    <>
      {start.isError && <p role="alert">{errorMessage(start.error)}</p>}

      {mine.length > 0 && (
        <QueueSection title="Mina påbörjade">
          {mine.map((card) => (
            <Card key={card.bearingId} card={card}>
              {card.startedAt && <p>Påbörjad {formatStarted(card.startedAt)}</p>}
              {/* Inspektionssidan kommer med US-2.2. Tills dess säger texten varför knappen inte går att trycka på. */}
              <button type="button" disabled aria-label={`Fortsätt ${card.serialNumber}`}>
                Fortsätt
              </button>
              <p className="queue-note">Inspektionen öppnas här när inspektionssidan är klar.</p>
            </Card>
          ))}
        </QueueSection>
      )}

      <QueueSection
        title="Väntar på inspektion (äldst först)"
        emptyText={waiting.length === 0 ? 'Inga lager väntar på inspektion.' : undefined}
      >
        {waiting.map((card) => (
          <Card key={card.bearingId} card={card}>
            <button
              type="button"
              aria-label={`Starta ${card.serialNumber}`}
              disabled={start.isPending}
              onClick={() => start.mutate(card.bearingId)}
            >
              Starta
            </button>
          </Card>
        ))}
      </QueueSection>
    </>
  )
}

function QueueSection({
  title,
  emptyText,
  children,
}: {
  title: string
  emptyText?: string
  children: ReactNode
}) {
  const id = useId()
  return (
    <section aria-labelledby={id} className="queue-section">
      <h2 id={id}>{title}</h2>
      {emptyText ? <p>{emptyText}</p> : <ul className="queue-cards">{children}</ul>}
    </section>
  )
}

function Card({ card, children }: { card: QueueCard; children: ReactNode }) {
  return (
    <li className="queue-card">
      <h3>{card.serialNumber}</h3>
      <p>{card.bearingTypeName}</p>
      <p>
        {card.customerName} · {card.orderNumber}
      </p>
      <p>{days(card.daysWaiting)}</p>
      {children}
    </li>
  )
}
