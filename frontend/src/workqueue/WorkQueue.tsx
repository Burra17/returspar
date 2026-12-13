import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useId, type ReactNode } from 'react'
import { useNavigate } from 'react-router'
import { ApiError, errorMessage } from '../api/client'
import { useAuth } from '../auth/auth'
import { formatDateTime } from '../orders/dateTime'
import { type BearingStatus } from '../orders/status'
import { Loading } from '../ui/Loading'
import { StatusBadge } from '../ui/StatusBadge'

// Det som alla kort i kön visar.
type CardInfo = {
  bearingId: number
  serialNumber: string
  bearingTypeName: string
  customerName: string
  orderNumber: string
}
type QueueCard = CardInfo & {
  receivedAt: string
  daysWaiting: number
  startedAt: string | null
}
// US-2.6: ett lager efter beslutet, med dagar sedan senaste steget.
type WorkCard = CardInfo & { status: BearingStatus; statusChangedAt: string; daysInStatus: number }
type Queue = { mine: QueueCard[]; waiting: QueueCard[]; inProgress: WorkCard[] }

const queueKey = ['work-queue']
const daysLabel = (count: number) => (count === 1 ? '1 dag' : `${count} dagar`)
// #91: korten säger vad dagarna gäller.
const waitedLabel = (count: number) => `Väntat ${daysLabel(count)}`
const inStatusLabel = (count: number) => `${daysLabel(count)} i status`

// Bara klockslaget om inspektionen påbörjades idag, annars datum och klockslag som i kundens vyer (9 dec 14:30).
function formatStarted(iso: string) {
  const started = new Date(iso)
  const time = started.toLocaleTimeString('sv-SE', { hour: '2-digit', minute: '2-digit' })
  const isToday = started.toDateString() === new Date().toDateString()
  return isToday ? time : formatDateTime(iso)
}

// Vy 5 Arbetskö (US-2.4). Stora kort, eftersom teknikern ofta har handskar på sig (skiss 02). Mina
// påbörjade överst, sedan lagren som väntar, äldst först så att ledtiden hålls nere.
export function WorkQueue() {
  const { authFetch } = useAuth()
  const queryClient = useQueryClient()
  const navigate = useNavigate()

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

  if (queue.isPending) return <Loading text="Laddar kön…" />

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

  const { mine, waiting, inProgress } = queue.data
  return (
    <>
      {start.isError && <p role="alert">{errorMessage(start.error)}</p>}

      {mine.length > 0 && (
        <QueueSection title="Mina påbörjade">
          {mine.map((card) => (
            <Card key={card.bearingId} card={card} daysText={waitedLabel(card.daysWaiting)}>
              {card.startedAt && <p>Påbörjad {formatStarted(card.startedAt)}</p>}
              <button
                type="button"
                aria-label={`Fortsätt ${card.serialNumber}`}
                onClick={() => navigate(`/inspektion/${card.bearingId}`)}
              >
                Fortsätt
              </button>
            </Card>
          ))}
        </QueueSection>
      )}

      {inProgress.length > 0 && (
        <QueueSection title="Mina i arbete">
          {inProgress.map((card) => (
            <Card key={card.bearingId} card={card} daysText={inStatusLabel(card.daysInStatus)}>
              <p>
                <StatusBadge status={card.status} />
              </p>
              <button
                type="button"
                aria-label={`Öppna ${card.serialNumber}`}
                onClick={() => navigate(`/inspektion/${card.bearingId}`)}
              >
                Öppna
              </button>
            </Card>
          ))}
        </QueueSection>
      )}

      <QueueSection
        title="Väntar på inspektion (äldst först)"
        emptyText={waiting.length === 0 ? 'Inga lager väntar på inspektion.' : undefined}
      >
        {waiting.map((card) => (
          <Card key={card.bearingId} card={card} daysText={waitedLabel(card.daysWaiting)}>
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

function Card({ card, daysText, children }: { card: CardInfo; daysText: string; children: ReactNode }) {
  return (
    <li className="queue-card">
      <h3>{card.serialNumber}</h3>
      <p>{card.bearingTypeName}</p>
      <p>
        {card.customerName} · {card.orderNumber}
      </p>
      <p>{daysText}</p>
      {children}
    </li>
  )
}
