// Lagrets status, i statusflödets ordning (docs/06). En ny status behöver också en färg i styles/components.css. API:t skickar namnen på engelska, som enumen i backenden.
export const bearingStatuses = [
  'Registered',
  'Received',
  'Inspected',
  'InProgress',
  'ReturnedToCustomer',
  'Scrapped',
  'Missing',
] as const

export type BearingStatus = (typeof bearingStatuses)[number]

// Record över alla statusar: kompilatorn säger till om en ny status saknar svensk text.
const labels: Record<BearingStatus, string> = {
  Registered: 'Registrerad',
  Received: 'Mottagen',
  Inspected: 'Inspekterad',
  InProgress: 'Under arbete',
  ReturnedToCustomer: 'Skickad tillbaka',
  Scrapped: 'Skrotad',
  Missing: 'Saknas',
}

const isKnown = (status: string): status is BearingStatus => status in labels

// En okänd status, till exempel från en nyare backend, visas med sitt engelska namn hellre än inte alls.
export const statusLabel = (status: string) => (isKnown(status) ? labels[status] : status)

// Antal lager per status i flödets ordning. Okända statusar sist.
export function sortedStatusCounts(counts: Record<string, number>) {
  const rank = (status: string) =>
    isKnown(status) ? bearingStatuses.indexOf(status) : bearingStatuses.length
  return Object.entries(counts).sort(([a], [b]) => rank(a) - rank(b))
}
