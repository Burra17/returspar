import { statusLabel, sortedStatusCounts } from '../orders/status'

// #87: lagrets status som en färgad etikett. Färgen kommer från data-status i CSS:en, och texten står
// alltid med, så att statusen inte bara bärs av färgen.
export function StatusBadge({ status, count }: { status: string; count?: number }) {
  const text = count === undefined ? statusLabel(status) : `${count} ${statusLabel(status)}`
  return (
    <span className="status-badge" data-status={status}>
      {text}
    </span>
  )
}

// Antal lager per status som etiketter, i flödets ordning. Skiljetecknet syns inte men läses upp.
export function StatusCounts({ counts }: { counts: Record<string, number> }) {
  return (
    <span className="status-counts">
      {sortedStatusCounts(counts).map(([status, count], index) => (
        <span key={status}>
          {index > 0 && <span className="visually-hidden"> · </span>}
          <StatusBadge status={status} count={count} />
        </span>
      ))}
    </span>
  )
}
